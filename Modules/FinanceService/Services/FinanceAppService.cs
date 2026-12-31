using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Application.Storage;
using EduCare.BuildingBlocks.Common.Pdf;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Finance.Contracts;
using EduCare.Modules.Finance.Domain;
using EduCare.Modules.Finance.Models;
using EduCare.Modules.Finance.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace EduCare.Modules.Finance.Services;

public sealed class FinanceAppService(
    IAuthorizationPolicyContext authz,
    FinanceDbContext db,
    IAuditEventRecorder audit,
    IClock clock,
    IPaymentGatewayAdapter gateway,
    ScopedTenantContext tenantContext,
    IStudentEnrollmentPort studentPort,
    IStudentRosterPort rosterPort,
    FinanceCacheHelper cache,
    IServiceProvider serviceProvider)
{
    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(
        IAuthorizationPolicyContext ctx, string permissionCode, bool requireTenantScope = true)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (requireTenantScope && !session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant.")); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }

    private static bool CanAccessBranch(AuthenticatedSessionSnapshot session, Guid branchId) =>
        session.AllBranchesAllowed || session.AllowedBranchIds.Contains(branchId);

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    // ─── DASHBOARD & ANALYTICS ──────────────────────────────────────────────

    public async Task<ServiceOutcome> GetDashboardAsync(Guid? branchId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null || session is null) { return authErr!; }
        if (branchId.HasValue && !CanAccessBranch(session, branchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_FORBIDDEN", "Branch access denied", "You do not have access to this branch.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var effectiveFrom = from ?? new DateOnly(today.Year, today.Month, 1).AddMonths(-5);
        var effectiveTo = to ?? today;

        string rangeKey = $"{effectiveFrom:yyyyMMdd}-{effectiveTo:yyyyMMdd}";
        string cacheKey = FinanceDomainRules.BuildDashboardCacheKey(tenantId, branchId, rangeKey);
        var cached = await cache.TryGetAsync<JsonElement?>(cacheKey, ct);
        if (cached.HasValue && cached.Value.ValueKind == JsonValueKind.Object)
        {
            return ServiceOutcome.Ok(cached.Value);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var invQuery = db.FeeInvoices.AsNoTracking()
            .Include(i => i.Items).Include(i => i.Concessions).Include(i => i.Allocations).Include(i => i.Fines)
            .Where(i => !i.IsVoided);
        var payQuery = db.Payments.AsNoTracking();
        var concQuery = db.FeeConcessions.AsNoTracking().Where(c => c.Status == ConcessionStatuses.Pending);
        var refQuery = db.FeeRefunds.AsNoTracking().Where(r => r.Status == RefundStatuses.PendingApproval);

        if (branchId.HasValue)
        {
            invQuery = invQuery.Where(i => i.BranchId == branchId.Value);
            payQuery = payQuery.Where(p => p.BranchId == branchId.Value);
            concQuery = concQuery.Where(c => c.BranchId == branchId.Value);
        }
        else if (!session.AllBranchesAllowed)
        {
            var allowed = session.AllowedBranchIds;
            invQuery = invQuery.Where(i => allowed.Contains(i.BranchId));
            payQuery = payQuery.Where(p => allowed.Contains(p.BranchId));
        }

        var invoices = await invQuery.ToListAsync(ct);
        var payments = await payQuery.ToListAsync(ct);
        int pendingConcessions = await concQuery.CountAsync(ct);
        int pendingRefunds = await refQuery.CountAsync(ct);

        var postedStatuses = new[] { PaymentStatuses.Posted, PaymentStatuses.PartiallyRefunded, PaymentStatuses.Refunded };
        var effectivePayments = payments.Where(p => postedStatuses.Contains(p.Status, StringComparer.OrdinalIgnoreCase)).ToList();
        decimal totalCollection = effectivePayments.Sum(p => p.Amount);
        decimal todayCollection = effectivePayments.Where(p => DateOnly.FromDateTime(p.ReceivedAtUtc.UtcDateTime) == today).Sum(p => p.Amount);
        decimal monthlyCollection = effectivePayments.Where(p =>
        {
            var d = p.ReceivedAtUtc.UtcDateTime;
            return d.Year == today.Year && d.Month == today.Month;
        }).Sum(p => p.Amount);

        decimal outstandingDues = 0m;
        int overdueInvoices = 0;
        int paidCount = 0;
        int partialCount = 0;
        int unpaidCount = 0;
        foreach (var inv in invoices)
        {
            var bal = InvoiceBalanceCalculator.Derive(inv);
            if (bal.DerivedStatus == "Paid") { paidCount++; }
            else if (bal.DerivedStatus == "PartiallyPaid") { partialCount++; }
            else { unpaidCount++; }
            if (bal.OutstandingBalance > 0m)
            {
                outstandingDues += bal.OutstandingBalance;
                if (inv.DueDate < today) { overdueInvoices++; }
            }
        }

        var onlinePayments = payments.Where(p => p.Method == PaymentMethod.Gateway).ToList();
        int onlineSucceeded = onlinePayments.Count(p => postedStatuses.Contains(p.Status, StringComparer.OrdinalIgnoreCase));
        decimal onlineSuccessRate = onlinePayments.Count == 0
            ? 0m
            : decimal.Round(((decimal)onlineSucceeded / onlinePayments.Count) * 100m, 2);

        var fromUtc = new DateTimeOffset(effectiveFrom.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var toUtc = new DateTimeOffset(effectiveTo.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
        var rangedPayments = effectivePayments.Where(p => p.ReceivedAtUtc >= fromUtc && p.ReceivedAtUtc <= toUtc).ToList();

        var monthlyTrend = rangedPayments
            .GroupBy(p => p.ReceivedAtUtc.UtcDateTime.ToString("yyyy-MM", CultureInfo.InvariantCulture))
            .OrderBy(g => g.Key)
            .Select(g => new { month = g.Key, amount = g.Sum(x => x.Amount), count = g.Count() })
            .ToList();

        var paymentModes = rangedPayments
            .GroupBy(p => p.Method.ToString())
            .Select(g => new { mode = g.Key, amount = g.Sum(x => x.Amount), count = g.Count() })
            .ToList();

        var branchCollection = rangedPayments
            .GroupBy(p => p.BranchId)
            .Select(g => new { branchId = g.Key, amount = g.Sum(x => x.Amount), count = g.Count() })
            .ToList();

        var payload = new
        {
            totalCollection = decimal.Round(totalCollection, 2),
            todayCollection = decimal.Round(todayCollection, 2),
            monthlyCollection = decimal.Round(monthlyCollection, 2),
            outstandingDues = decimal.Round(outstandingDues, 2),
            overdueInvoices,
            pendingConcessions,
            pendingRefunds,
            onlinePaymentSuccessRate = onlineSuccessRate,
            monthlyTrend,
            paidVsUnpaid = new { paid = paidCount, partiallyPaid = partialCount, unpaid = unpaidCount },
            paymentModes,
            branchCollection
        };

        await cache.TrySetAsync(cacheKey, JsonSerializer.SerializeToElement(payload), FinanceCacheHelper.DashboardTtl, ct);
        return ServiceOutcome.Ok(payload);
    }

    // ─── FEE CATEGORIES & STRUCTURES ────────────────────────────────────────

    public async Task<ServiceOutcome> ListFeeCategoriesAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.FeeCategories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateFeeCategoryAsync(CreateFeeCategoryRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage);
        if (authErr is not null || session is null) { return authErr!; }
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid category", "Code and name are required.");
        }

        var cat = new FeeCategory
        {
            TenantId = session.ActiveTenantId!.Value,
            Code = req.Code.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            Description = req.Description?.Trim(),
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = session.UserId.ToString("D")
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.FeeCategories.Add(cat);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(ct);
            return ServiceOutcome.Fail(409, "DUPLICATE_CATEGORY", "Duplicate code", "A fee category with this code already exists.");
        }
        return ServiceOutcome.Created("/api/v1/finance/fee-categories", cat);
    }

    public async Task<ServiceOutcome> ListFeeStructuresAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.FeeStructures.AsNoTracking().Include(s => s.Items).OrderBy(s => s.Code).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> GetFeeStructureAsync(Guid id, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var s = await db.FeeStructures.AsNoTracking().Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id, ct);
        return s is null ? ServiceOutcome.Fail(404, "FEE_STRUCTURE_NOT_FOUND", "Not found", "Fee structure not found.") : ServiceOutcome.Ok(s);
    }

    public async Task<ServiceOutcome> CreateFeeStructureAsync(CreateFeeStructureRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage);
        if (authErr is not null || session is null) { return authErr!; }

        var validation = new CreateFeeStructureValidator().Validate(req);
        if (!validation.IsValid)
        {
            return ServiceOutcome.Fail(400, "INVALID_STRUCTURE_ITEMS", "Invalid items", string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        var structure = new FeeStructure
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            AcademicSessionId = req.AcademicSessionId,
            ScopeType = req.ScopeType?.Trim().ToLowerInvariant(),
            ScopeId = req.ScopeId,
            Code = req.Code.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            Description = req.Description?.Trim(),
            Currency = req.Currency.Trim().ToUpperInvariant(),
            CreatedAtUtc = now,
            CreatedBy = session.UserId.ToString("D")
        };
        foreach (var item in req.Items)
        {
            structure.Items.Add(new FeeStructureItem
            {
                TenantId = tenantId,
                FeeStructureId = structure.Id,
                FeeCategoryId = item.FeeCategoryId,
                Label = item.Label.Trim(),
                Amount = decimal.Round(item.Amount, 4),
                InstalmentNumber = item.InstalmentNumber,
                DueDate = item.DueDate,
                IsOptional = item.IsOptional
            });
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.FeeStructures.Add(structure);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(ct);
            return ServiceOutcome.Fail(409, "DUPLICATE_STRUCTURE", "Duplicate code", "A fee structure with this code already exists.");
        }
        return ServiceOutcome.Created($"/api/v1/finance/fee-structures/{structure.Id}", structure);
    }

    public async Task<ServiceOutcome> UpdateFeeStructureAsync(Guid id, UpdateFeeStructureRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.Items.Count == 0 || req.Items.Any(i => i.Amount <= 0m || i.InstalmentNumber < 1))
        {
            return ServiceOutcome.Fail(400, "INVALID_STRUCTURE_ITEMS", "Invalid items", "Fee structures require positive item amounts and instalment numbers >= 1.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var structure = await db.FeeStructures.Include(s => s.Items).FirstOrDefaultAsync(s => s.Id == id, ct);
        if (structure is null) { return ServiceOutcome.Fail(404, "FEE_STRUCTURE_NOT_FOUND", "Not found", "Fee structure not found."); }

        structure.Name = req.Name.Trim();
        structure.Description = req.Description?.Trim();
        structure.Currency = req.Currency.Trim().ToUpperInvariant();
        structure.IsActive = req.IsActive;
        structure.BranchId = req.BranchId;
        structure.AcademicSessionId = req.AcademicSessionId;
        structure.ScopeType = req.ScopeType?.Trim().ToLowerInvariant();
        structure.ScopeId = req.ScopeId;
        structure.UpdatedAtUtc = clock.UtcNow;

        db.FeeStructureItems.RemoveRange(structure.Items);
        foreach (var item in req.Items)
        {
            db.FeeStructureItems.Add(new FeeStructureItem
            {
                TenantId = tenantId,
                FeeStructureId = structure.Id,
                FeeCategoryId = item.FeeCategoryId,
                Label = item.Label.Trim(),
                Amount = decimal.Round(item.Amount, 4),
                InstalmentNumber = item.InstalmentNumber,
                DueDate = item.DueDate,
                IsOptional = item.IsOptional
            });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(structure);
    }

    public async Task<ServiceOutcome> AssignStudentsToStructureAsync(Guid structureId, AssignStudentsToStructureRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.StudentIds.Count == 0)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "No students selected", "Provide at least one student ID.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        bool exists = await db.FeeStructures.AnyAsync(s => s.Id == structureId && s.IsActive, ct);
        if (!exists) { return ServiceOutcome.Fail(404, "FEE_STRUCTURE_NOT_FOUND", "Not found", "Active fee structure not found."); }

        int assigned = 0;
        int skipped = 0;
        DateTimeOffset now = clock.UtcNow;
        foreach (var sid in req.StudentIds.Distinct())
        {
            bool dup = await db.StudentFeeAssignments.AnyAsync(
                a => a.StudentId == sid && a.FeeStructureId == structureId && a.AcademicSessionId == req.AcademicSessionId, ct);
            if (dup) { skipped++; continue; }
            db.StudentFeeAssignments.Add(new StudentFeeAssignment
            {
                TenantId = tenantId,
                StudentId = sid,
                FeeStructureId = structureId,
                AcademicSessionId = req.AcademicSessionId,
                Notes = req.Notes?.Trim(),
                AssignedByUserId = session.UserId,
                AssignedAtUtc = now
            });
            assigned++;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { structureId, assigned, skipped });
    }

    // ─── INVOICES (INDIVIDUAL, BULK, FINES, VOID, PDF) ──────────────────────

    public async Task<ServiceOutcome> ListInvoicesAsync(
        Guid? studentId, Guid? branchId, string? status, bool overdueOnly, string? search,
        int page, int pageSize, bool pagedShape, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null || session is null) { return authErr!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.FeeInvoices.AsNoTracking()
            .Include(i => i.Items).Include(i => i.Allocations).Include(i => i.Concessions).Include(i => i.Fines)
            .AsQueryable();

        if (studentId.HasValue) { q = q.Where(i => i.StudentId == studentId.Value); }
        if (branchId.HasValue)
        {
            if (!CanAccessBranch(session, branchId.Value))
            {
                return ServiceOutcome.Fail(403, "BRANCH_FORBIDDEN", "Branch access denied", "You do not have access to this branch.");
            }
            q = q.Where(i => i.BranchId == branchId.Value);
        }
        else if (!session.AllBranchesAllowed)
        {
            var allowed = session.AllowedBranchIds;
            q = q.Where(i => allowed.Contains(i.BranchId));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = $"%{search.Trim()}%";
            q = q.Where(i => EF.Functions.ILike(i.InvoiceNumber, pattern));
        }

        var raw = await q.OrderByDescending(i => i.CreatedAtUtc).Take(500).ToListAsync(ct);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var enriched = raw.Select(inv => new
        {
            inv.Id,
            inv.InvoiceNumber,
            inv.StudentId,
            inv.BranchId,
            inv.AcademicSessionId,
            inv.FeeStructureId,
            inv.InstalmentNumber,
            inv.Currency,
            inv.IssueDate,
            inv.DueDate,
            inv.IsVoided,
            inv.VoidReason,
            inv.CreatedAtUtc,
            balance = InvoiceBalanceCalculator.Derive(inv)
        }).AsEnumerable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            enriched = enriched.Where(x => string.Equals(x.balance.DerivedStatus, status.Trim(), StringComparison.OrdinalIgnoreCase));
        }
        if (overdueOnly)
        {
            enriched = enriched.Where(x => !x.IsVoided && x.balance.OutstandingBalance > 0m && x.DueDate < today);
        }

        var list = enriched.ToList();
        if (!pagedShape)
        {
            return ServiceOutcome.Ok(list.Take(100));
        }

        int safePage = Math.Max(1, page);
        int safeSize = Math.Clamp(pageSize, 1, 100);
        var items = list.Skip((safePage - 1) * safeSize).Take(safeSize).ToList();
        return ServiceOutcome.Ok(new { items, totalCount = list.Count, page = safePage, pageSize = safeSize });
    }

    public async Task<ServiceOutcome> GetInvoiceAsync(Guid invoiceId, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue) { return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var inv = await db.FeeInvoices.AsNoTracking()
            .Include(i => i.Items).Include(i => i.Allocations).Include(i => i.Concessions).Include(i => i.Fines)
            .FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (inv is null) { return ServiceOutcome.Fail(404, "INVOICE_NOT_FOUND", "Not found", "Invoice not found."); }

        if (!authz.HasPermission(PermissionCodes.FinanceRead))
        {
            Guid? selfId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            bool allowed = selfId == inv.StudentId || await studentPort.CanUserAccessStudentAspectAsync(tenantId, session.UserId, inv.StudentId, "fees", ct);
            if (!allowed) { return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only view your own or linked child's invoices."); }
        }
        else if (!CanAccessBranch(session, inv.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_FORBIDDEN", "Branch access denied", "You do not have access to this branch.");
        }

        return ServiceOutcome.Ok(new
        {
            inv.Id, inv.InvoiceNumber, inv.StudentId, inv.BranchId, inv.AcademicSessionId, inv.FeeStructureId,
            inv.InstalmentNumber, inv.Currency, inv.IssueDate, inv.DueDate, inv.IsVoided, inv.VoidReason,
            inv.Items, inv.Fines, inv.Allocations, inv.Concessions,
            balance = InvoiceBalanceCalculator.Derive(inv)
        });
    }

    public async Task<ServiceOutcome> CreateInvoiceAsync(CreateInvoiceRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect);
        if (authErr is not null || session is null) { return authErr!; }
        if (!CanAccessBranch(session, req.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_FORBIDDEN", "Branch access denied", "You do not have access to this branch.");
        }
        if (req.Items.Count == 0 || req.Items.Any(i => i.Amount <= 0m))
        {
            return ServiceOutcome.Fail(400, "INVALID_INVOICE_ITEMS", "Invalid items", "Invoices require at least one positive line item.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        var invoice = new FeeInvoice
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            StudentId = req.StudentId,
            AcademicSessionId = req.AcademicSessionId,
            FeeStructureId = req.FeeStructureId,
            InstalmentNumber = req.InstalmentNumber,
            InvoiceNumber = $"INV-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            Currency = req.Currency.Trim().ToUpperInvariant(),
            IssueDate = DateOnly.FromDateTime(now.UtcDateTime),
            DueDate = req.DueDate,
            CreatedAtUtc = now,
            CreatedBy = session.UserId.ToString("D")
        };
        foreach (var item in req.Items)
        {
            invoice.Items.Add(new FeeInvoiceItem
            {
                TenantId = tenantId,
                FeeInvoiceId = invoice.Id,
                Description = item.Description.Trim(),
                Amount = decimal.Round(item.Amount, 4)
            });
        }

        decimal total = invoice.Items.Sum(i => i.Amount);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.FeeInvoices.Add(invoice);
        db.FeeLedgerEntries.Add(new FeeLedgerEntry
        {
            TenantId = tenantId, StudentId = req.StudentId, EntryType = "Invoice",
            ReferenceId = invoice.InvoiceNumber, Currency = invoice.Currency,
            DebitAmount = total, CreditAmount = 0m, OccurredAtUtc = now
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "finance.invoice_created", "fee_invoice",
            invoice.Id.ToString("D"), "succeeded", invoice.InvoiceNumber, correlationId, null,
            outboxEventType: "finance.invoice.generated",
            outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, invoiceId = invoice.Id, invoice.StudentId, invoice.InvoiceNumber, total }),
            cancellationToken: ct);

        return ServiceOutcome.Created($"/api/v1/finance/invoices/{invoice.Id}", new { invoice.Id, invoice.InvoiceNumber, balance = InvoiceBalanceCalculator.Derive(invoice) });
    }

    public async Task<ServiceOutcome> GenerateInvoicesAsync(GenerateInvoicesRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect);
        if (authErr is not null || session is null) { return authErr!; }
        if (!CanAccessBranch(session, req.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_FORBIDDEN", "Branch access denied", "You do not have access to this branch.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var structure = await db.FeeStructures.AsNoTracking().Include(s => s.Items)
            .FirstOrDefaultAsync(s => s.Id == req.FeeStructureId && s.IsActive, ct);
        if (structure is null) { return ServiceOutcome.Fail(404, "FEE_STRUCTURE_NOT_FOUND", "Not found", "Active fee structure not found."); }
        if (structure.Items.Count == 0) { return ServiceOutcome.Fail(400, "EMPTY_STRUCTURE", "Empty structure", "Fee structure contains no line items."); }

        List<Guid> targetStudents;
        if (req.StudentIds is { Count: > 0 })
        {
            targetStudents = req.StudentIds.Distinct().ToList();
        }
        else if (!string.IsNullOrWhiteSpace(req.ScopeType) && req.ScopeId.HasValue)
        {
            var roster = await rosterPort.ListStudentsForScopeAsync(tenantId, req.BranchId, req.ScopeType, req.ScopeId.Value, ct);
            targetStudents = roster.Select(r => r.StudentId).Distinct().ToList();
        }
        else
        {
            targetStudents = await db.StudentFeeAssignments.AsNoTracking()
                .Where(a => a.FeeStructureId == structure.Id && a.IsActive && (!req.AcademicSessionId.HasValue || a.AcademicSessionId == req.AcademicSessionId))
                .Select(a => a.StudentId).Distinct().ToListAsync(ct);
        }

        if (targetStudents.Count == 0)
        {
            return ServiceOutcome.Ok(new { preview = req.Preview, eligibleCount = 0, existingCount = 0, createdCount = 0, totalAmount = 0m, items = Array.Empty<object>() });
        }

        var existingSet = await db.FeeInvoices.AsNoTracking()
            .Where(i => targetStudents.Contains(i.StudentId)
                && i.FeeStructureId == structure.Id
                && i.AcademicSessionId == req.AcademicSessionId
                && !i.IsVoided)
            .Select(i => new { i.StudentId, i.InstalmentNumber })
            .ToListAsync(ct);

        var instalments = structure.Items.Where(i => !i.IsOptional).GroupBy(i => i.InstalmentNumber).OrderBy(g => g.Key).ToList();
        if (instalments.Count == 0)
        {
            instalments = structure.Items.GroupBy(i => i.InstalmentNumber).OrderBy(g => g.Key).ToList();
        }

        DateTimeOffset now = clock.UtcNow;
        int existingCount = 0;
        int createdCount = 0;
        decimal totalAmount = 0m;
        var previewRows = new List<object>();

        foreach (var sid in targetStudents)
        {
            foreach (var grp in instalments)
            {
                bool alreadyExists = existingSet.Any(e => e.StudentId == sid && e.InstalmentNumber == grp.Key);
                decimal instTotal = grp.Sum(i => i.Amount);
                var dueDate = grp.Select(i => i.DueDate).FirstOrDefault(d => d.HasValue) ?? req.DueDate;

                if (alreadyExists)
                {
                    existingCount++;
                    previewRows.Add(new { studentId = sid, instalmentNumber = grp.Key, amount = instTotal, dueDate, status = "AlreadyExists" });
                    continue;
                }

                totalAmount += instTotal;
                previewRows.Add(new { studentId = sid, instalmentNumber = grp.Key, amount = instTotal, dueDate, status = "Ready" });
                if (req.Preview) { continue; }

                var invoice = new FeeInvoice
                {
                    TenantId = tenantId,
                    BranchId = req.BranchId,
                    StudentId = sid,
                    AcademicSessionId = req.AcademicSessionId,
                    FeeStructureId = structure.Id,
                    InstalmentNumber = grp.Key,
                    InvoiceNumber = $"INV-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
                    Currency = structure.Currency,
                    IssueDate = DateOnly.FromDateTime(now.UtcDateTime),
                    DueDate = dueDate,
                    CreatedAtUtc = now,
                    CreatedBy = session.UserId.ToString("D")
                };
                foreach (var line in grp)
                {
                    invoice.Items.Add(new FeeInvoiceItem
                    {
                        TenantId = tenantId,
                        FeeInvoiceId = invoice.Id,
                        Description = line.Label,
                        Amount = decimal.Round(line.Amount, 4)
                    });
                }
                db.FeeInvoices.Add(invoice);
                db.FeeLedgerEntries.Add(new FeeLedgerEntry
                {
                    TenantId = tenantId,
                    StudentId = sid,
                    EntryType = "Invoice",
                    ReferenceId = invoice.InvoiceNumber,
                    Currency = invoice.Currency,
                    DebitAmount = instTotal,
                    CreditAmount = 0m,
                    OccurredAtUtc = now
                });
                createdCount++;
            }
        }

        if (!req.Preview && createdCount > 0)
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "finance.bulk_invoices_generated",
                "fee_structure", structure.Id.ToString("D"), "succeeded", $"{createdCount} invoices created", correlationId, null,
                outboxEventType: "finance.invoice.generated",
                outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, feeStructureId = structure.Id, createdCount, totalAmount }),
                cancellationToken: ct);
        }

        return ServiceOutcome.Ok(new
        {
            preview = req.Preview,
            eligibleCount = previewRows.Count,
            existingCount,
            createdCount,
            totalAmount = decimal.Round(totalAmount, 2),
            items = previewRows.Take(200)
        });
    }

    public async Task<ServiceOutcome> ApplyFineAsync(Guid invoiceId, ApplyFineRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.Amount <= 0m || string.IsNullOrWhiteSpace(req.Reason))
        {
            return ServiceOutcome.Fail(400, "INVALID_FINE", "Invalid fine", "Fine amount must be positive and include a reason.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var inv = await db.FeeInvoices.FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (inv is null) { return ServiceOutcome.Fail(404, "INVOICE_NOT_FOUND", "Not found", "Invoice not found."); }
        if (inv.IsVoided) { return ServiceOutcome.Fail(409, "INVOICE_VOIDED", "Voided", "Cannot apply a fine to a voided invoice."); }
        if (!CanAccessBranch(session, inv.BranchId)) { return ServiceOutcome.Fail(403, "BRANCH_FORBIDDEN", "Denied", "No access to this branch."); }

        var fine = new FeeInvoiceFine
        {
            TenantId = tenantId,
            FeeInvoiceId = invoiceId,
            Amount = decimal.Round(req.Amount, 4),
            Reason = req.Reason.Trim(),
            AppliedByUserId = session.UserId,
            AppliedAtUtc = now
        };
        db.FeeInvoiceFines.Add(fine);
        db.FeeLedgerEntries.Add(new FeeLedgerEntry
        {
            TenantId = tenantId, StudentId = inv.StudentId, EntryType = "Fine",
            ReferenceId = inv.InvoiceNumber, Currency = inv.Currency,
            DebitAmount = fine.Amount, CreditAmount = 0m, OccurredAtUtc = now
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, inv.BranchId, session.UserId, "user", "finance.fine_applied", "fee_invoice",
            invoiceId.ToString("D"), "succeeded", $"{inv.Currency} {fine.Amount:F2}: {fine.Reason}", correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/finance/invoices/{invoiceId}", fine);
    }

    public async Task<ServiceOutcome> VoidInvoiceAsync(Guid invoiceId, VoidInvoiceRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceApprove);
        if (authErr is not null || session is null) { return authErr!; }
        if (string.IsNullOrWhiteSpace(req.Reason))
        {
            return ServiceOutcome.Fail(400, "REASON_REQUIRED", "Reason required", "Provide a cancellation reason.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var inv = await db.FeeInvoices.Include(i => i.Allocations).FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (inv is null) { return ServiceOutcome.Fail(404, "INVOICE_NOT_FOUND", "Not found", "Invoice not found."); }
        if (inv.IsVoided) { return ServiceOutcome.Fail(409, "INVOICE_ALREADY_VOID", "Already void", "This invoice is already voided."); }

        decimal netPaid = inv.Allocations.Where(a => !a.IsReversal).Sum(a => a.AllocatedAmount)
            - inv.Allocations.Where(a => a.IsReversal).Sum(a => a.AllocatedAmount);
        if (netPaid > 0m)
        {
            return ServiceOutcome.Fail(409, "INVOICE_HAS_PAYMENTS", "Has active payments", "Refund or reverse allocated payments before voiding this invoice.");
        }

        inv.IsVoided = true;
        inv.VoidReason = req.Reason.Trim();
        inv.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, inv.BranchId, session.UserId, "user", "finance.invoice_voided", "fee_invoice",
            invoiceId.ToString("D"), "succeeded", inv.VoidReason, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { inv.Id, inv.InvoiceNumber, inv.IsVoided, inv.VoidReason });
    }

    public async Task<ServiceOutcome> GetInvoicePdfAsync(Guid invoiceId, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue) { return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var inv = await db.FeeInvoices.AsNoTracking()
            .Include(i => i.Items).Include(i => i.Concessions).Include(i => i.Allocations).Include(i => i.Fines)
            .FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (inv is null) { return ServiceOutcome.Fail(404, "INVOICE_NOT_FOUND", "Not found", "Invoice not found."); }

        if (!authz.HasPermission(PermissionCodes.FinanceRead))
        {
            Guid? selfId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            bool allowed = selfId == inv.StudentId || await studentPort.CanUserAccessStudentAspectAsync(tenantId, session.UserId, inv.StudentId, "fees", ct);
            if (!allowed) { return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Not authorized to download this invoice."); }
        }

        var bal = InvoiceBalanceCalculator.Derive(inv);
        var lines = new List<string>
        {
            $"Invoice Number: {inv.InvoiceNumber}",
            $"Status: {bal.DerivedStatus}",
            $"Issue Date: {inv.IssueDate:yyyy-MM-dd}  Due Date: {inv.DueDate:yyyy-MM-dd}",
            $"Student ID: {inv.StudentId:D}",
            $"Gross Charges: {inv.Currency} {bal.GrossTotal:F2}",
            $"Approved Concessions: {inv.Currency} {bal.ApprovedConcessions:F2}",
            $"Late Fines: {inv.Currency} {bal.TotalFines:F2}",
            $"Payments Applied: {inv.Currency} {(bal.ActiveAllocations - bal.ReversedAllocations):F2}",
            $"Outstanding Balance: {inv.Currency} {bal.OutstandingBalance:F2}",
            "--- Line Items ---"
        };
        foreach (var item in inv.Items)
        {
            lines.Add($"- {item.Description}: {inv.Currency} {item.Amount:F2}");
        }
        byte[] pdf = SimplePdfBuilder.BuildSinglePageTextPdf("EduCare Fee Invoice", lines);

        var objectStorage = serviceProvider.GetService<IObjectStorageService>();
        if (objectStorage is not null)
        {
            try
            {
                using var ms = new MemoryStream(pdf);
                _ = await objectStorage.PutPrivateObjectAsync(tenantId, "finance-invoices", ".pdf", ms, "application/pdf", ct);
            }
            catch (Exception) { /* Storage archival is best-effort when object storage credentials are unconfigured */ }
        }
        return ServiceOutcome.File(pdf, "application/pdf", $"invoice-{inv.InvoiceNumber}.pdf");
    }

    // ─── CONCESSIONS (MAKER-CHECKER) ────────────────────────────────────────

    public async Task<ServiceOutcome> ListConcessionsAsync(string? status, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.FeeConcessions.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) { q = q.Where(c => c.Status == status.Trim()); }
        return ServiceOutcome.Ok(await q.OrderByDescending(c => c.RequestedAtUtc).Take(200).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> RequestConcessionAsync(RequestConcessionRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.Amount <= 0m || string.IsNullOrWhiteSpace(req.Reason))
        {
            return ServiceOutcome.Fail(400, "INVALID_AMOUNT", "Invalid request", "Concession amount must be positive and include a reason.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var inv = await db.FeeInvoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == req.FeeInvoiceId, ct);
        if (inv is null) { return ServiceOutcome.Fail(404, "INVOICE_NOT_FOUND", "Not found", "Fee invoice not found."); }
        if (inv.IsVoided) { return ServiceOutcome.Fail(409, "INVOICE_VOIDED", "Voided", "Cannot request a concession on a voided invoice."); }

        var concession = new FeeConcession
        {
            TenantId = tenantId,
            BranchId = inv.BranchId,
            FeeInvoiceId = req.FeeInvoiceId,
            ConcessionType = req.ConcessionType.Trim(),
            Amount = decimal.Round(req.Amount, 4),
            Reason = req.Reason.Trim(),
            Status = ConcessionStatuses.Pending,
            RequestedByUserId = session.UserId,
            RequestedAtUtc = clock.UtcNow
        };
        db.FeeConcessions.Add(concession);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, inv.BranchId, session.UserId, "user", "finance.concession_requested",
            "fee_concession", concession.Id.ToString("D"), "succeeded", $"{concession.ConcessionType} {concession.Amount:F2}", correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created("/api/v1/finance/concessions", concession);
    }

    public async Task<ServiceOutcome> DecideConcessionAsync(Guid concessionId, DecideApprovalRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceApprove);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var conc = await db.FeeConcessions.FirstOrDefaultAsync(c => c.Id == concessionId, ct);
        if (conc is null) { return ServiceOutcome.Fail(404, "CONCESSION_NOT_FOUND", "Not found", "Concession not found."); }
        if (conc.Status != ConcessionStatuses.Pending) { return ServiceOutcome.Fail(409, "CONCESSION_ALREADY_DECIDED", "Already decided", "This concession has already been decided."); }
        if (FinanceDomainRules.IsMakerCheckerViolation(conc.RequestedByUserId, session.UserId))
        {
            return ServiceOutcome.Fail(403, "MAKER_CHECKER_VIOLATION", "Denied", "Requestor cannot approve or reject their own concession.");
        }

        if (req.Approve)
        {
            var inv = await db.FeeInvoices.AsNoTracking()
                .Include(i => i.Items).Include(i => i.Concessions).Include(i => i.Allocations).Include(i => i.Fines)
                .FirstAsync(i => i.Id == conc.FeeInvoiceId, ct);
            var bal = InvoiceBalanceCalculator.Derive(inv);
            if (conc.Amount > bal.OutstandingBalance)
            {
                return ServiceOutcome.Fail(409, "EXCEEDS_INVOICE_BALANCE", "Exceeds balance", "Concession amount exceeds the remaining invoice balance.");
            }
        }

        conc.Status = req.Approve ? ConcessionStatuses.Approved : ConcessionStatuses.Rejected;
        conc.ApprovedByUserId = session.UserId;
        conc.DecisionNotes = req.Remarks?.Trim();
        conc.DecidedAtUtc = clock.UtcNow;
        conc.UpdatedAtUtc = conc.DecidedAtUtc;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, conc.BranchId, session.UserId, "user", "finance.concession_decided", "fee_concession",
            concessionId.ToString("D"), "succeeded", conc.Status, correlationId, null,
            outboxEventType: req.Approve ? "finance.concession.approved" : null,
            outboxPayloadJson: req.Approve ? JsonSerializer.Serialize(new { tenantId, concessionId, conc.FeeInvoiceId, conc.Amount }) : null,
            cancellationToken: ct);
        return ServiceOutcome.Ok(conc);
    }

    // ─── PAYMENTS (OFFLINE, ONLINE, WEBHOOKS, RECEIPTS) ─────────────────────

    public async Task<ServiceOutcome> ListPaymentsAsync(Guid? studentId, Guid? branchId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null || session is null) { return authErr!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.Payments.AsNoTracking().Include(p => p.Allocations).AsQueryable();
        if (studentId.HasValue) { q = q.Where(p => p.StudentId == studentId.Value); }
        if (branchId.HasValue) { q = q.Where(p => p.BranchId == branchId.Value); }
        else if (!session.AllBranchesAllowed)
        {
            var allowed = session.AllowedBranchIds;
            q = q.Where(p => allowed.Contains(p.BranchId));
        }

        var payments = await q.OrderByDescending(p => p.ReceivedAtUtc).Take(150).ToListAsync(ct);
        var payIds = payments.Select(p => p.Id).ToList();
        var receipts = await db.FeeReceipts.AsNoTracking().Where(r => payIds.Contains(r.PaymentId)).ToListAsync(ct);
        return ServiceOutcome.Ok(payments.Select(p => new
        {
            p.Id, p.BranchId, p.StudentId, method = p.Method.ToString(), p.Currency, p.Amount,
            p.IdempotencyKey, p.ProviderName, p.ProviderOrderId, p.ProviderReference, p.ExternalReference,
            p.Status, p.Notes, p.ReceivedAtUtc, p.Allocations,
            receipt = receipts.FirstOrDefault(r => r.PaymentId == p.Id && r.Status != "Cancelled")
        }));
    }

    public async Task<ServiceOutcome> RecordPaymentAsync(RecordPaymentRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect);
        if (authErr is not null || session is null) { return authErr!; }
        if (!CanAccessBranch(session, req.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_FORBIDDEN", "Branch access denied", "You do not have access to this branch.");
        }

        var validation = new RecordPaymentValidator().Validate(req);
        if (!validation.IsValid)
        {
            return ServiceOutcome.Fail(400, "INVALID_PAYMENT", "Invalid payment", string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }
        if (req.Allocations.Sum(a => a.Amount) > req.Amount)
        {
            return ServiceOutcome.Fail(400, "OVER_ALLOCATED", "Invalid allocation", "Allocated total cannot exceed payment amount.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        string idem = req.IdempotencyKey.Trim();
        DateTimeOffset now = clock.UtcNow;

        Guid? cachedPayId = await cache.TryGetIdempotentPaymentIdAsync(tenantId, idem, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (cachedPayId.HasValue)
        {
            var cachedExisting = await db.Payments.AsNoTracking().Include(p => p.Allocations).FirstOrDefaultAsync(p => p.Id == cachedPayId.Value, ct);
            if (cachedExisting is not null)
            {
                return ServiceOutcome.Ok(new { duplicate = true, payment = cachedExisting });
            }
        }

        var existing = await db.Payments.AsNoTracking().Include(p => p.Allocations)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.IdempotencyKey == idem, ct);
        if (existing is not null)
        {
            await cache.SetIdempotentPaymentIdAsync(tenantId, idem, existing.Id, ct);
            return ServiceOutcome.Ok(new { duplicate = true, payment = existing });
        }

        if (req.Allocations.Count > 0)
        {
            var requestedIds = req.Allocations.Select(a => a.FeeInvoiceId).Distinct().ToList();
            var matched = await db.FeeInvoices.AsNoTracking()
                .Include(i => i.Items).Include(i => i.Allocations).Include(i => i.Concessions).Include(i => i.Fines)
                .Where(i => requestedIds.Contains(i.Id) && i.StudentId == req.StudentId && !i.IsVoided)
                .ToListAsync(ct);
            if (matched.Count != requestedIds.Count)
            {
                return ServiceOutcome.Fail(404, "INVOICE_NOT_FOUND", "Invalid target", "One or more target invoices do not exist for this student or are voided.");
            }
            foreach (var alloc in req.Allocations)
            {
                var inv = matched.First(m => m.Id == alloc.FeeInvoiceId);
                var bal = InvoiceBalanceCalculator.Derive(inv);
                if (bal.OutstandingBalance <= 0m)
                {
                    return ServiceOutcome.Fail(409, "INVOICE_ALREADY_PAID", "Already paid", $"Invoice {inv.InvoiceNumber} is already settled.");
                }
                if (alloc.Amount > bal.OutstandingBalance)
                {
                    return ServiceOutcome.Fail(409, "EXCEEDS_INVOICE_BALANCE", "Exceeds balance", $"Allocation exceeds remaining due balance on invoice {inv.InvoiceNumber}.");
                }
            }
        }

        var payment = new Payment
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            StudentId = req.StudentId,
            Method = req.Method,
            Currency = req.Currency.Trim().ToUpperInvariant(),
            Amount = decimal.Round(req.Amount, 4),
            IdempotencyKey = idem,
            ExternalReference = req.ExternalReference?.Trim(),
            Notes = req.Notes?.Trim(),
            Status = PaymentStatuses.Posted,
            CollectorUserId = session.UserId,
            ReceivedAtUtc = now
        };
        foreach (var alloc in req.Allocations)
        {
            payment.Allocations.Add(new PaymentAllocation
            {
                TenantId = tenantId, PaymentId = payment.Id, FeeInvoiceId = alloc.FeeInvoiceId,
                AllocatedAmount = decimal.Round(alloc.Amount, 4), IsReversal = false, AllocatedAtUtc = now
            });
        }
        var receipt = new FeeReceipt
        {
            TenantId = tenantId, PaymentId = payment.Id,
            ReceiptNumber = $"RCPT-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            Status = "Issued", IssuedAtUtc = now
        };

        db.Payments.Add(payment);
        db.FeeReceipts.Add(receipt);
        db.FeeLedgerEntries.Add(new FeeLedgerEntry
        {
            TenantId = tenantId, StudentId = req.StudentId, EntryType = "Payment",
            ReferenceId = receipt.ReceiptNumber, Currency = payment.Currency,
            DebitAmount = 0m, CreditAmount = payment.Amount, OccurredAtUtc = now
        });

        await TryAutoPostPaymentJournalAsync(tenantId, session.UserId, payment, receipt.ReceiptNumber, now, ct);

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(ct);
            await using var retryTx = await db.Database.BeginTransactionAsync(ct);
            var winner = await db.Payments.AsNoTracking().Include(p => p.Allocations)
                .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.IdempotencyKey == idem, ct);
            return winner is not null
                ? ServiceOutcome.Ok(new { duplicate = true, payment = winner })
                : ServiceOutcome.Fail(409, "PAYMENT_CONFLICT", "Conflict", "Concurrent duplicate payment detected.");
        }

        await cache.SetIdempotentPaymentIdAsync(tenantId, idem, payment.Id, ct);
        decimal unallocatedAdvance = payment.Amount - payment.Allocations.Sum(a => a.AllocatedAmount);
        await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "finance.payment_posted", "payment",
            payment.Id.ToString("D"), "succeeded", receipt.ReceiptNumber, correlationId, null,
            outboxEventType: "finance.payment.completed",
            outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, paymentId = payment.Id, payment.StudentId, payment.Amount, receipt.ReceiptNumber, unallocatedAdvance }),
            cancellationToken: ct);

        return ServiceOutcome.Created($"/api/v1/finance/payments/{payment.Id}", new { duplicate = false, payment, receipt, unallocatedAdvance });
    }

    private async Task TryAutoPostPaymentJournalAsync(Guid tenantId, Guid actorId, Payment payment, string receiptNumber, DateTimeOffset now, CancellationToken ct)
    {
        string debitCode = payment.Method == PaymentMethod.Cash ? "1000" : "1010";
        var accounts = await db.Accounts.AsNoTracking()
            .Where(a => a.IsActive && (a.Code == debitCode || a.Code == "4000"))
            .ToListAsync(ct);
        var drAcct = accounts.FirstOrDefault(a => a.Code == debitCode);
        var crAcct = accounts.FirstOrDefault(a => a.Code == "4000");
        if (drAcct is null || crAcct is null) { return; }

        var entry = new JournalEntry
        {
            TenantId = tenantId,
            EntryNumber = $"JRN-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            EntryDate = DateOnly.FromDateTime(now.UtcDateTime),
            Description = $"Auto-posted fee payment {receiptNumber} ({payment.Method})",
            Currency = payment.Currency,
            ReferenceType = "FeePayment",
            ReferenceId = payment.Id.ToString("D"),
            PostedByUserId = actorId,
            PostedAtUtc = now
        };
        entry.Lines.Add(new JournalEntryLine { TenantId = tenantId, JournalEntryId = entry.Id, AccountId = drAcct.Id, DebitAmount = payment.Amount, CreditAmount = 0m, Memo = receiptNumber });
        entry.Lines.Add(new JournalEntryLine { TenantId = tenantId, JournalEntryId = entry.Id, AccountId = crAcct.Id, DebitAmount = 0m, CreditAmount = payment.Amount, Memo = receiptNumber });
        db.JournalEntries.Add(entry);
    }

    public async Task<ServiceOutcome> CreateGatewayOrderAsync(CreateGatewayOrderRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue)
        {
            return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant.");
        }
        if (!req.FeeInvoiceId.HasValue)
        {
            return ServiceOutcome.Fail(400, "INVOICE_ID_REQUIRED", "Invoice required", "Gateway checkout orders must reference a valid tenant fee invoice.");
        }

        Guid tenantId = session.ActiveTenantId.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var inv = await db.FeeInvoices.AsNoTracking()
            .Include(i => i.Items).Include(i => i.Allocations).Include(i => i.Concessions).Include(i => i.Fines)
            .FirstOrDefaultAsync(i => i.Id == req.FeeInvoiceId.Value, ct);
        if (inv is null) { return ServiceOutcome.Fail(404, "INVOICE_NOT_FOUND", "Not found", "Fee invoice not found."); }

        if (!authz.HasPermission(PermissionCodes.FinanceCollect))
        {
            Guid? selfId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            bool allowed = selfId == inv.StudentId || await studentPort.CanUserAccessStudentAspectAsync(tenantId, session.UserId, inv.StudentId, "fees", ct);
            if (!allowed)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only initiate payment for your own or linked child's fee invoice.");
            }
        }

        var balance = InvoiceBalanceCalculator.Derive(inv);
        if (balance.OutstandingBalance <= 0m)
        {
            return ServiceOutcome.Fail(409, "INVOICE_ALREADY_PAID", "Already settled", "This invoice has no remaining balance due.");
        }

        decimal payableAmount = req.Amount > 0m ? Math.Min(req.Amount, balance.OutstandingBalance) : balance.OutstandingBalance;
        var order = await gateway.CreateOrderAsync(payableAmount, inv.Currency, inv.InvoiceNumber, req.IdempotencyKey, ct);

        var pending = new Payment
        {
            TenantId = tenantId,
            BranchId = inv.BranchId,
            StudentId = inv.StudentId,
            Method = PaymentMethod.Gateway,
            Currency = inv.Currency,
            Amount = decimal.Round(payableAmount, 4),
            IdempotencyKey = string.IsNullOrWhiteSpace(req.IdempotencyKey) ? $"gw-{order.ProviderOrderId}" : req.IdempotencyKey.Trim(),
            ProviderName = order.ProviderName,
            ProviderOrderId = order.ProviderOrderId,
            ExternalReference = inv.Id.ToString("D"),
            Status = PaymentStatuses.Pending,
            CollectorUserId = session.UserId,
            ReceivedAtUtc = clock.UtcNow
        };
        db.Payments.Add(pending);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ServiceOutcome.Ok(new
        {
            paymentId = pending.Id,
            order.ProviderName,
            order.ProviderOrderId,
            order.AmountMinorUnits,
            order.Currency,
            invoiceId = inv.Id,
            inv.InvoiceNumber
        });
    }

    public async Task<ServiceOutcome> VerifyGatewayPaymentAsync(VerifyGatewayPaymentRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue)
        {
            return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active tenant.");
        }
        if (!gateway.VerifyPaymentSignature(req.ProviderOrderId, req.ProviderPaymentId, req.Signature))
        {
            return ServiceOutcome.Fail(401, "INVALID_WEBHOOK_SIGNATURE", "Verification failed", "Payment gateway signature verification failed.");
        }

        Guid tenantId = session.ActiveTenantId.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var payment = await db.Payments.FirstOrDefaultAsync(p => p.Id == req.PaymentId && p.ProviderOrderId == req.ProviderOrderId, ct);
        if (payment is null) { return ServiceOutcome.Fail(404, "PAYMENT_NOT_FOUND", "Not found", "Pending gateway payment not found."); }
        if (payment.Status == PaymentStatuses.Posted)
        {
            var existingReceipt = await db.FeeReceipts.AsNoTracking().FirstOrDefaultAsync(r => r.PaymentId == payment.Id, ct);
            return ServiceOutcome.Ok(new { duplicate = true, payment, receipt = existingReceipt });
        }

        payment.Status = PaymentStatuses.Posted;
        payment.ProviderReference = req.ProviderPaymentId.Trim();
        payment.UpdatedAtUtc = now;

        if (Guid.TryParse(payment.ExternalReference, out var invoiceId))
        {
            db.PaymentAllocations.Add(new PaymentAllocation
            {
                TenantId = tenantId, PaymentId = payment.Id, FeeInvoiceId = invoiceId,
                AllocatedAmount = payment.Amount, IsReversal = false, AllocatedAtUtc = now
            });
        }

        var receipt = new FeeReceipt
        {
            TenantId = tenantId, PaymentId = payment.Id,
            ReceiptNumber = $"RCPT-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            Status = "Issued", IssuedAtUtc = now
        };
        db.FeeReceipts.Add(receipt);
        db.FeeLedgerEntries.Add(new FeeLedgerEntry
        {
            TenantId = tenantId, StudentId = payment.StudentId, EntryType = "GatewayPayment",
            ReferenceId = receipt.ReceiptNumber, Currency = payment.Currency,
            DebitAmount = 0m, CreditAmount = payment.Amount, OccurredAtUtc = now
        });
        await TryAutoPostPaymentJournalAsync(tenantId, session.UserId, payment, receipt.ReceiptNumber, now, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, payment.BranchId, session.UserId, "user", "finance.gateway_payment_verified",
            "payment", payment.Id.ToString("D"), "succeeded", receipt.ReceiptNumber, correlationId, null,
            outboxEventType: "finance.payment.completed",
            outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, paymentId = payment.Id, payment.StudentId, payment.Amount, receipt.ReceiptNumber }),
            cancellationToken: ct);
        return ServiceOutcome.Ok(new { duplicate = false, payment, receipt });
    }

    public async Task<ServiceOutcome> HandleRazorpayWebhookAsync(string rawBody, string? signatureHeader, string? eventIdHeader, CancellationToken ct)
    {
        if (!gateway.VerifyWebhookSignature(rawBody, signatureHeader ?? string.Empty))
        {
            return ServiceOutcome.Fail(401, "INVALID_WEBHOOK_SIGNATURE", "Invalid signature", "Webhook signature verification failed.");
        }

        string eventId = eventIdHeader ?? string.Empty;
        string eventType = "unknown";
        string? orderId = null;
        string? providerPaymentId = null;
        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            if (doc.RootElement.TryGetProperty("event", out var evProp)) { eventType = evProp.GetString() ?? "unknown"; }
            if (doc.RootElement.TryGetProperty("payload", out var payloadEl) &&
                payloadEl.TryGetProperty("payment", out var payWrapper) &&
                payWrapper.TryGetProperty("entity", out var entity))
            {
                if (entity.TryGetProperty("order_id", out var oid)) { orderId = oid.GetString(); }
                if (entity.TryGetProperty("id", out var pid)) { providerPaymentId = pid.GetString(); }
            }
            if (string.IsNullOrWhiteSpace(eventId))
            {
                string digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawBody)));
                string accountId = doc.RootElement.TryGetProperty("account_id", out var acct) ? acct.GetString() ?? "unknown" : "unknown";
                eventId = $"{accountId}:{digest}";
            }
        }
        catch (JsonException)
        {
            return ServiceOutcome.Fail(400, "INVALID_WEBHOOK_PAYLOAD", "Invalid JSON", "Webhook body is not valid JSON.");
        }

        if (await cache.IsWebhookSeenAsync(eventId, ct))
        {
            return ServiceOutcome.Ok(new { duplicate = true, alreadyProcessed = true, providerEventId = eventId });
        }

        tenantContext.SetPlatformScope();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        bool exists = await db.PaymentGatewayEvents.AnyAsync(e => e.ProviderName == gateway.ProviderName && e.ProviderEventId == eventId, ct);
        if (exists)
        {
            await cache.MarkWebhookSeenAsync(eventId, ct);
            return ServiceOutcome.Ok(new { duplicate = true, alreadyProcessed = true, providerEventId = eventId });
        }

        DateTimeOffset now = clock.UtcNow;
        Guid? matchedTenantId = null;
        if (!string.IsNullOrWhiteSpace(orderId))
        {
            var payment = await db.Payments.FirstOrDefaultAsync(p => p.ProviderOrderId == orderId, ct);
            if (payment is not null)
            {
                matchedTenantId = payment.TenantId;
                if (string.Equals(eventType, "payment.captured", StringComparison.OrdinalIgnoreCase) && payment.Status != PaymentStatuses.Posted)
                {
                    payment.Status = PaymentStatuses.Posted;
                    payment.ProviderReference = providerPaymentId ?? payment.ProviderReference;
                    payment.UpdatedAtUtc = now;
                    if (Guid.TryParse(payment.ExternalReference, out var invoiceId))
                    {
                        db.PaymentAllocations.Add(new PaymentAllocation
                        {
                            TenantId = payment.TenantId, PaymentId = payment.Id, FeeInvoiceId = invoiceId,
                            AllocatedAmount = payment.Amount, IsReversal = false, AllocatedAtUtc = now
                        });
                    }
                    bool hasReceipt = await db.FeeReceipts.AnyAsync(r => r.PaymentId == payment.Id, ct);
                    if (!hasReceipt)
                    {
                        db.FeeReceipts.Add(new FeeReceipt
                        {
                            TenantId = payment.TenantId, PaymentId = payment.Id,
                            ReceiptNumber = $"RCPT-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
                            Status = "Issued", IssuedAtUtc = now
                        });
                    }
                    db.FeeLedgerEntries.Add(new FeeLedgerEntry
                    {
                        TenantId = payment.TenantId, StudentId = payment.StudentId, EntryType = "GatewayWebhookPayment",
                        ReferenceId = providerPaymentId ?? orderId, Currency = payment.Currency,
                        DebitAmount = 0m, CreditAmount = payment.Amount, OccurredAtUtc = now
                    });
                }
                else if (string.Equals(eventType, "payment.failed", StringComparison.OrdinalIgnoreCase) && payment.Status == PaymentStatuses.Pending)
                {
                    payment.Status = PaymentStatuses.Failed;
                    payment.ProviderReference = providerPaymentId ?? payment.ProviderReference;
                    payment.UpdatedAtUtc = now;
                }
            }
        }

        db.PaymentGatewayEvents.Add(new PaymentGatewayEvent
        {
            TenantId = matchedTenantId,
            ProviderName = gateway.ProviderName,
            ProviderEventId = eventId,
            EventType = eventType,
            PayloadJson = rawBody,
            ReceivedAtUtc = now,
            ProcessedAtUtc = now
        });

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(ct);
            return ServiceOutcome.Ok(new { duplicate = true, alreadyProcessed = true, providerEventId = eventId });
        }

        await cache.MarkWebhookSeenAsync(eventId, ct);
        return ServiceOutcome.Ok(new { duplicate = false, accepted = true, providerEventId = eventId, eventType });
    }

    public async Task<ServiceOutcome> ReissueReceiptAsync(Guid receiptId, CancelReissueReceiptRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceApprove);
        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var original = await db.FeeReceipts.FirstOrDefaultAsync(r => r.Id == receiptId, ct);
        if (original is null) { return ServiceOutcome.Fail(404, "RECEIPT_NOT_FOUND", "Not found", "Receipt not found."); }
        if (original.Status == "Cancelled")
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_RECEIPT", "Already reissued", "This receipt has already been cancelled and reissued.");
        }

        original.Status = "Cancelled";
        original.CancellationReason = req.Reason.Trim();
        var reissued = new FeeReceipt
        {
            TenantId = tenantId,
            PaymentId = original.PaymentId,
            ReceiptNumber = $"RCPT-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            Status = "Reissued",
            ReissuedFromReceiptId = original.Id,
            IssuedAtUtc = now
        };
        db.FeeReceipts.Add(reissued);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "finance.receipt_reissued", "fee_receipt",
            reissued.Id.ToString("D"), "succeeded", $"Replaced {original.ReceiptNumber}", correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { cancelledReceiptId = original.Id, reissuedReceipt = reissued });
    }

    public async Task<ServiceOutcome> GetPaymentAsync(Guid paymentId, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var payment = await db.Payments.AsNoTracking().Include(p => p.Allocations).FirstOrDefaultAsync(p => p.Id == paymentId, ct);
        if (payment is null) { return ServiceOutcome.Fail(404, "PAYMENT_NOT_FOUND", "Not found", "Payment not found."); }
        var receipt = await db.FeeReceipts.AsNoTracking().FirstOrDefaultAsync(r => r.PaymentId == paymentId && r.Status != "Cancelled", ct);
        return ServiceOutcome.Ok(new { payment, receipt });
    }

    public async Task<ServiceOutcome> AllocatePaymentAsync(Guid paymentId, AllocatePaymentRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.Allocations is null || req.Allocations.Count == 0 || req.Allocations.Any(a => a.Amount <= 0m))
        {
            return ServiceOutcome.Fail(400, "INVALID_ALLOCATION", "Invalid allocation", "Provide one or more positive invoice allocation amounts.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var payment = await db.Payments.Include(p => p.Allocations).FirstOrDefaultAsync(p => p.Id == paymentId, ct);
        if (payment is null) { return ServiceOutcome.Fail(404, "PAYMENT_NOT_FOUND", "Not found", "Payment not found."); }

        decimal alreadyAllocated = payment.Allocations.Where(a => !a.IsReversal).Sum(a => a.AllocatedAmount)
            - payment.Allocations.Where(a => a.IsReversal).Sum(a => a.AllocatedAmount);
        decimal requestedTotal = req.Allocations.Sum(a => decimal.Round(a.Amount, 4));
        if (alreadyAllocated + requestedTotal > payment.Amount)
        {
            return ServiceOutcome.Fail(409, "OVER_ALLOCATION", "Exceeds payment", "Requested allocations exceed the remaining unallocated payment balance.");
        }

        foreach (var item in req.Allocations)
        {
            var inv = await db.FeeInvoices.AsNoTracking()
                .Include(i => i.Items).Include(i => i.Allocations).Include(i => i.Concessions).Include(i => i.Fines)
                .FirstOrDefaultAsync(i => i.Id == item.FeeInvoiceId, ct);
            if (inv is null) { return ServiceOutcome.Fail(404, "INVOICE_NOT_FOUND", "Not found", $"Invoice {item.FeeInvoiceId} not found."); }
            var bal = InvoiceBalanceCalculator.Derive(inv);
            if (bal.OutstandingBalance <= 0m) { return ServiceOutcome.Fail(409, "INVOICE_ALREADY_PAID", "Already paid", $"Invoice {inv.InvoiceNumber} is already settled."); }
            if (item.Amount > bal.OutstandingBalance) { return ServiceOutcome.Fail(409, "EXCEEDS_INVOICE_BALANCE", "Exceeds due", $"Allocation exceeds remaining due balance on invoice {inv.InvoiceNumber}."); }
            db.PaymentAllocations.Add(new PaymentAllocation
            {
                TenantId = tenantId, PaymentId = payment.Id, FeeInvoiceId = inv.Id,
                AllocatedAmount = decimal.Round(item.Amount, 4), IsReversal = false, AllocatedAtUtc = clock.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(tenantId, payment.BranchId, session.UserId, "user", "finance.payment_allocated", "payment",
            paymentId.ToString("D"), "succeeded", $"{requestedTotal:F2}", correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { paymentId, allocated = requestedTotal, remainingUnallocated = payment.Amount - (alreadyAllocated + requestedTotal) });
    }

    public async Task<ServiceOutcome> GetReceiptPdfAsync(Guid receiptOrPaymentId, bool byPaymentId, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue)
        {
            return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant.");
        }
        Guid tenantId = session.ActiveTenantId.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var receipt = byPaymentId
            ? await db.FeeReceipts.AsNoTracking().OrderByDescending(r => r.IssuedAtUtc).FirstOrDefaultAsync(r => r.PaymentId == receiptOrPaymentId && r.Status != "Cancelled", ct)
            : await db.FeeReceipts.AsNoTracking().FirstOrDefaultAsync(r => r.Id == receiptOrPaymentId, ct);
        if (receipt is null) { return ServiceOutcome.Fail(404, "RECEIPT_NOT_FOUND", "Not found", "Receipt not found."); }
        var payment = await db.Payments.AsNoTracking().FirstAsync(p => p.Id == receipt.PaymentId, ct);

        if (!authz.HasPermission(PermissionCodes.FinanceRead))
        {
            Guid? selfId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            bool allowed = selfId == payment.StudentId || await studentPort.CanUserAccessStudentAspectAsync(tenantId, session.UserId, payment.StudentId, "fees", ct);
            if (!allowed)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only download receipts for your own or linked child's payments.");
            }
        }

        var lines = new List<string>
        {
            $"Receipt Number: {receipt.ReceiptNumber}",
            $"Status: {receipt.Status}",
            $"Issued At (UTC): {receipt.IssuedAtUtc:u}",
            $"Payment ID: {payment.Id:D}",
            $"Student ID: {payment.StudentId:D}",
            $"Method: {payment.Method}",
            $"Amount: {payment.Currency} {payment.Amount:F2}",
            $"Reference: {payment.ExternalReference ?? payment.ProviderReference ?? "N/A"}"
        };
        byte[] pdf = SimplePdfBuilder.BuildSinglePageTextPdf("EduCare Fee Receipt", lines);
        return ServiceOutcome.File(pdf, "application/pdf", $"receipt-{receipt.ReceiptNumber}.pdf");
    }

    // ─── REFUNDS (MAKER-CHECKER) ────────────────────────────────────────────

    public async Task<ServiceOutcome> ListRefundsAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.FeeRefunds.AsNoTracking().OrderByDescending(r => r.RequestedAtUtc).Take(150).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> RequestRefundAsync(RequestRefundRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.Amount <= 0m || string.IsNullOrWhiteSpace(req.Reason))
        {
            return ServiceOutcome.Fail(400, "INVALID_AMOUNT", "Invalid refund", "Refund amount must be positive and include a reason.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var payment = await db.Payments.AsNoTracking().FirstOrDefaultAsync(p => p.Id == req.PaymentId, ct);
        if (payment is null) { return ServiceOutcome.Fail(404, "PAYMENT_NOT_FOUND", "Not found", "Payment not found."); }
        if (payment.Status is PaymentStatuses.Pending or PaymentStatuses.Failed)
        {
            return ServiceOutcome.Fail(409, "INVALID_PAYMENT_STATE", "Not refundable", "Only posted payments can be refunded.");
        }

        decimal committed = await db.FeeRefunds.AsNoTracking()
            .Where(r => r.PaymentId == req.PaymentId && r.Status != RefundStatuses.Rejected)
            .SumAsync(r => r.Amount, ct);
        if (!FinanceDomainRules.IsValidRefundAmount(req.Amount, payment.Amount, committed))
        {
            decimal remaining = FinanceDomainRules.ComputeRefundableRemaining(payment.Amount, committed);
            return ServiceOutcome.Fail(409, "EXCEEDS_REFUNDABLE_AMOUNT", "Exceeds refundable amount", $"Maximum refundable amount for this payment is {payment.Currency} {remaining:F2}.");
        }

        var refund = new FeeRefund
        {
            TenantId = tenantId,
            PaymentId = req.PaymentId,
            FeeInvoiceId = req.FeeInvoiceId,
            Amount = decimal.Round(req.Amount, 4),
            Currency = payment.Currency,
            Reason = req.Reason.Trim(),
            Status = RefundStatuses.PendingApproval,
            RequestedByUserId = session.UserId,
            RequestedAtUtc = clock.UtcNow
        };
        db.FeeRefunds.Add(refund);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, payment.BranchId, session.UserId, "user", "finance.refund_requested", "fee_refund",
            refund.Id.ToString("D"), "succeeded", $"{refund.Currency} {refund.Amount:F2}", correlationId, null,
            outboxEventType: "finance.refund.requested",
            outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, refundId = refund.Id, paymentId = payment.Id, refund.Amount }),
            cancellationToken: ct);
        return ServiceOutcome.Created("/api/v1/finance/refunds", refund);
    }

    public async Task<ServiceOutcome> DecideRefundAsync(Guid refundId, DecideApprovalRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceApprove);
        if (authErr is not null || session is null) { return authErr!; }
        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail(403, "STEP_UP_REQUIRED", "Step-up required", "Step-up authentication is required to approve or reject refunds.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var refund = await db.FeeRefunds.FirstOrDefaultAsync(r => r.Id == refundId, ct);
        if (refund is null) { return ServiceOutcome.Fail(404, "REFUND_NOT_FOUND", "Not found", "Refund not found."); }
        if (refund.Status != RefundStatuses.PendingApproval)
        {
            return ServiceOutcome.Fail(409, "REFUND_ALREADY_DECIDED", "Already decided", "This refund request has already been decided.");
        }
        if (FinanceDomainRules.IsMakerCheckerViolation(refund.RequestedByUserId, session.UserId))
        {
            return ServiceOutcome.Fail(403, "MAKER_CHECKER_VIOLATION", "Independent approval required", "The refund requestor cannot approve or reject their own refund.");
        }

        refund.Status = req.Approve ? RefundStatuses.Approved : RefundStatuses.Rejected;
        refund.ApprovedByUserId = session.UserId;
        refund.DecisionNotes = req.Remarks?.Trim();
        refund.DecidedAtUtc = now;
        refund.UpdatedAtUtc = now;

        if (req.Approve)
        {
            var payment = await db.Payments.FirstAsync(p => p.Id == refund.PaymentId, ct);
            decimal priorApproved = await db.FeeRefunds.AsNoTracking()
                .Where(r => r.PaymentId == refund.PaymentId && r.Id != refund.Id && (r.Status == RefundStatuses.Approved || r.Status == RefundStatuses.Executed))
                .SumAsync(r => r.Amount, ct);
            if (priorApproved + refund.Amount > payment.Amount)
            {
                return ServiceOutcome.Fail(409, "EXCEEDS_REFUNDABLE_AMOUNT", "Exceeds refundable amount", "Approving this refund would exceed the original payment amount.");
            }
            payment.Status = (priorApproved + refund.Amount) >= payment.Amount ? PaymentStatuses.Refunded : PaymentStatuses.PartiallyRefunded;
            payment.UpdatedAtUtc = now;
            refund.ProcessedAtUtc = now;

            if (refund.FeeInvoiceId.HasValue)
            {
                db.PaymentAllocations.Add(new PaymentAllocation
                {
                    TenantId = tenantId, PaymentId = refund.PaymentId, FeeInvoiceId = refund.FeeInvoiceId.Value,
                    AllocatedAmount = refund.Amount, IsReversal = true, AllocatedAtUtc = now
                });
            }
            db.FeeLedgerEntries.Add(new FeeLedgerEntry
            {
                TenantId = tenantId, StudentId = payment.StudentId, EntryType = "RefundReversal",
                ReferenceId = refund.Id.ToString("D"), Currency = refund.Currency,
                DebitAmount = refund.Amount, CreditAmount = 0m, OccurredAtUtc = now
            });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "finance.refund_decided", "fee_refund",
            refundId.ToString("D"), "succeeded", refund.Status, correlationId, null,
            outboxEventType: req.Approve ? "finance.refund.approved" : null,
            outboxPayloadJson: req.Approve ? JsonSerializer.Serialize(new { tenantId, refundId, refund.PaymentId, refund.Amount }) : null,
            cancellationToken: ct);
        return ServiceOutcome.Ok(refund);
    }

    // ─── PARENT / STUDENT FEE PORTAL ────────────────────────────────────────

    public async Task<ServiceOutcome> GetPortalMyFeesAsync(Guid? requestedStudentId, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue)
        {
            return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active tenant.");
        }
        Guid tenantId = session.ActiveTenantId.Value;

        var targetIds = new List<Guid>();
        if (requestedStudentId.HasValue)
        {
            if (authz.HasPermission(PermissionCodes.FinanceRead))
            {
                targetIds.Add(requestedStudentId.Value);
            }
            else
            {
                Guid? self = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
                bool ok = self == requestedStudentId.Value || await studentPort.CanUserAccessStudentAspectAsync(tenantId, session.UserId, requestedStudentId.Value, "fees", ct);
                if (!ok) { return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You are not authorized to view fees for this student."); }
                targetIds.Add(requestedStudentId.Value);
            }
        }
        else
        {
            Guid? self = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            if (self.HasValue) { targetIds.Add(self.Value); }
            var children = await studentPort.ListLinkedChildIdsAsync(tenantId, session.UserId, ct);
            foreach (var c in children)
            {
                if (await studentPort.CanUserAccessStudentAspectAsync(tenantId, session.UserId, c, "fees", ct))
                {
                    targetIds.Add(c);
                }
            }
            targetIds = targetIds.Distinct().ToList();
        }

        if (targetIds.Count == 0)
        {
            return ServiceOutcome.Ok(new { totalOutstanding = 0m, overdueCount = 0, invoices = Array.Empty<object>(), payments = Array.Empty<object>() });
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var invoices = await db.FeeInvoices.AsNoTracking()
            .Include(i => i.Items).Include(i => i.Concessions).Include(i => i.Allocations).Include(i => i.Fines)
            .Where(i => targetIds.Contains(i.StudentId) && !i.IsVoided)
            .OrderBy(i => i.DueDate).ToListAsync(ct);
        var payments = await db.Payments.AsNoTracking()
            .Where(p => targetIds.Contains(p.StudentId))
            .OrderByDescending(p => p.ReceivedAtUtc).Take(100).ToListAsync(ct);
        var payIds = payments.Select(p => p.Id).ToList();
        var receipts = await db.FeeReceipts.AsNoTracking().Where(r => payIds.Contains(r.PaymentId) && r.Status != "Cancelled").ToListAsync(ct);

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        decimal totalOutstanding = 0m;
        int overdueCount = 0;
        var invDtos = invoices.Select(inv =>
        {
            var bal = InvoiceBalanceCalculator.Derive(inv);
            if (bal.OutstandingBalance > 0m)
            {
                totalOutstanding += bal.OutstandingBalance;
                if (inv.DueDate < today) { overdueCount++; }
            }
            return new { inv.Id, inv.StudentId, inv.InvoiceNumber, inv.Currency, inv.IssueDate, inv.DueDate, isOverdue = bal.OutstandingBalance > 0m && inv.DueDate < today, balance = bal };
        }).ToList();

        return ServiceOutcome.Ok(new
        {
            totalOutstanding = decimal.Round(totalOutstanding, 2),
            overdueCount,
            invoices = invDtos,
            payments = payments.Select(p => new
            {
                p.Id, p.StudentId, method = p.Method.ToString(), p.Currency, p.Amount, p.Status, p.ProviderOrderId,
                p.ExternalReference, p.ReceivedAtUtc,
                receiptId = receipts.FirstOrDefault(r => r.PaymentId == p.Id)?.Id,
                receiptNumber = receipts.FirstOrDefault(r => r.PaymentId == p.Id)?.ReceiptNumber
            })
        });
    }
}
