using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Campus.Contracts;
using EduCare.Modules.Campus.Domain;
using EduCare.Modules.Campus.Models;
using EduCare.Modules.Campus.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Campus.Services;

public sealed class CampusAppService(
    IAuthorizationPolicyContext authz,
    CampusDbContext db,
    IClock clock,
    IAuditEventRecorder audit,
    IStudentDirectoryPort studentPort,
    IEmployeeDirectoryPort employeePort)
{
    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException?.GetType().GetProperty("SqlState")?.GetValue(ex.InnerException) as string == "23505";

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        if (!session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }

    // ─── DASHBOARD ──────────────────────────────────────────────────────────

    public async Task<ServiceOutcome> GetDashboardAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        DateTimeOffset now = clock.UtcNow;

        int titles = await db.LibraryItems.AsNoTracking().CountAsync(i => !i.IsArchived, ct);
        int copies = await db.LibraryCopies.AsNoTracking().CountAsync(ct);
        int activeLoans = await db.LibraryLoans.AsNoTracking().CountAsync(l => l.ReturnedAtUtc == null, ct);
        int overdueLoans = await db.LibraryLoans.AsNoTracking().CountAsync(l => l.ReturnedAtUtc == null && l.DueAtUtc < now, ct);

        int vehicles = await db.TransportVehicles.AsNoTracking().CountAsync(v => v.IsActive, ct);
        int routes = await db.TransportRoutes.AsNoTracking().CountAsync(r => r.IsActive, ct);
        int transportAssignments = await db.TransportAssignments.AsNoTracking().CountAsync(a => a.Status == "Active", ct);

        int hostels = await db.Hostels.AsNoTracking().CountAsync(h => h.IsActive, ct);
        int totalBeds = await db.HostelBeds.AsNoTracking().CountAsync(ct);
        int occupiedBeds = await db.HostelBeds.AsNoTracking().CountAsync(b => b.Status == BedStatus.Occupied, ct);

        int assets = await db.InventoryAssets.AsNoTracking().CountAsync(ct);
        int lowStock = await db.InventoryAssets.AsNoTracking().CountAsync(a => a.QuantityOnHand <= a.ReorderLevel, ct);
        int openMaintenance = await db.MaintenanceTickets.AsNoTracking().CountAsync(t => t.Status != "Resolved" && t.Status != "Closed", ct);

        int activeVisitors = await db.VisitorLogs.AsNoTracking().CountAsync(v => v.CheckedOutAtUtc == null, ct);
        int pendingGatePasses = await db.GatePasses.AsNoTracking().CountAsync(g => g.Status == GatePassStatus.Pending, ct);

        return ServiceOutcome.Ok(new
        {
            libraryTitles = titles,
            libraryCopies = copies,
            activeLoans,
            overdueLoans,
            vehicles,
            routes,
            transportAssignments,
            hostels,
            totalBeds,
            occupiedBeds,
            occupancyPercent = totalBeds == 0 ? 0m : decimal.Round(occupiedBeds * 100m / totalBeds, 1),
            assets,
            lowStockAssets = lowStock,
            openMaintenance,
            activeVisitors,
            pendingGatePasses
        });
    }

    // ─── LIBRARY POLICY ─────────────────────────────────────────────────────

    public async Task<ServiceOutcome> GetLibraryPolicyAsync(CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var policy = await db.LibraryPolicies.AsNoTracking().FirstOrDefaultAsync(ct)
            ?? new LibraryPolicy { TenantId = session.ActiveTenantId!.Value, UpdatedAtUtc = clock.UtcNow };
        return ServiceOutcome.Ok(policy);
    }

    public async Task<ServiceOutcome> UpsertLibraryPolicyAsync(LibraryPolicyRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusLibraryManage);
        if (err is not null || session is null) { return err!; }
        if (req.StandardLoanDays < 1 || req.StandardLoanDays > 180 || req.MaxRenewals < 0 || req.MaxRenewals > 10 || req.DailyFineRate < 0m || req.MaxFineAmount < 0m || req.GracePeriodDays < 0)
        {
            return ServiceOutcome.Fail(400, "INVALID_POLICY", "Invalid policy", "Verify loan days, renewals, grace days, and fine amounts.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var policy = await db.LibraryPolicies.FirstOrDefaultAsync(ct);
        if (policy is null)
        {
            policy = new LibraryPolicy { TenantId = tenantId };
            db.LibraryPolicies.Add(policy);
        }

        policy.StandardLoanDays = req.StandardLoanDays;
        policy.MaxRenewals = req.MaxRenewals;
        policy.MaxBooksPerStudent = Math.Clamp(req.MaxBooksPerStudent, 1, 50);
        policy.MaxBooksPerEmployee = Math.Clamp(req.MaxBooksPerEmployee, 1, 50);
        policy.DailyFineRate = decimal.Round(req.DailyFineRate, 4);
        policy.MaxFineAmount = decimal.Round(req.MaxFineAmount, 4);
        policy.GracePeriodDays = req.GracePeriodDays;
        policy.UpdatedAtUtc = clock.UtcNow;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(tenantId, null, session.UserId, "user", "campus.library_policy_updated", "library_policy", tenantId.ToString("D"), "succeeded", null, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(policy);
    }

    // ─── LIBRARY CATALOG & COPIES ───────────────────────────────────────────

    public Task<ServiceOutcome> ListLibraryItemsAsync(CancellationToken ct) =>
        ListLibraryItemsAsync(null, null, false, ct);

    public async Task<ServiceOutcome> ListLibraryItemsAsync(string? search, string? category, bool includeArchived, CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.LibraryItems.AsNoTracking().Include(i => i.Copies).AsQueryable();
        if (!includeArchived) { query = query.Where(i => !i.IsArchived); }
        if (!string.IsNullOrWhiteSpace(category))
        {
            string cat = category.Trim();
            query = query.Where(i => EF.Functions.ILike(i.Category, cat));
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = $"%{search.Trim()}%";
            query = query.Where(i => EF.Functions.ILike(i.Title, pattern) || EF.Functions.ILike(i.Author, pattern) || (i.Isbn != null && EF.Functions.ILike(i.Isbn, pattern)));
        }

        var items = await query.OrderBy(i => i.Title).Take(200).ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }

    public async Task<ServiceOutcome> CreateLibraryItemAsync(CreateLibraryItemRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusLibraryManage);
        if (err is not null || session is null) { return err!; }
        if (string.IsNullOrWhiteSpace(req.Title) || string.IsNullOrWhiteSpace(req.Author))
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid book details", "Title and author are required.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var item = new LibraryItem
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            Isbn = req.Isbn?.Trim(),
            Title = req.Title.Trim(),
            Author = req.Author.Trim(),
            Publisher = req.Publisher?.Trim(),
            Edition = req.Edition?.Trim(),
            RackLocation = req.RackLocation?.Trim(),
            Category = string.IsNullOrWhiteSpace(req.Category) ? "General" : req.Category.Trim(),
            DailyFineRate = Math.Max(0m, decimal.Round(req.DailyFineRate, 4))
        };

        foreach (string bc in (req.Barcodes ?? []).Where(b => !string.IsNullOrWhiteSpace(b)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            item.Copies.Add(new LibraryCopy
            {
                TenantId = tenantId,
                LibraryItemId = item.Id,
                Barcode = bc.Trim().ToUpperInvariant(),
                Status = CopyStatus.Available
            });
        }

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.LibraryItems.Add(item);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ServiceOutcome.Created($"/api/v1/library/items/{item.Id}", item);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_BARCODE", "Duplicate barcode", "One or more barcodes already exist in your library catalog.");
        }
    }

    public async Task<ServiceOutcome> UpdateLibraryItemAsync(Guid itemId, UpdateLibraryItemRequest req, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.CampusLibraryManage);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.LibraryItems.FirstOrDefaultAsync(i => i.Id == itemId, ct);
        if (item is null) { return ServiceOutcome.Fail(404, "ITEM_NOT_FOUND", "Not found", "Library book not found."); }

        item.Isbn = req.Isbn?.Trim();
        item.Title = req.Title.Trim();
        item.Author = req.Author.Trim();
        item.Publisher = req.Publisher?.Trim();
        item.Edition = req.Edition?.Trim();
        item.RackLocation = req.RackLocation?.Trim();
        item.Category = string.IsNullOrWhiteSpace(req.Category) ? "General" : req.Category.Trim();
        item.DailyFineRate = Math.Max(0m, decimal.Round(req.DailyFineRate, 4));
        item.IsArchived = req.IsArchived;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(item);
    }

    public async Task<ServiceOutcome> AddLibraryCopiesAsync(Guid itemId, AddLibraryCopiesRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusLibraryManage);
        if (err is not null || session is null) { return err!; }
        var barcodes = (req.Barcodes ?? []).Where(b => !string.IsNullOrWhiteSpace(b)).Select(b => b.Trim().ToUpperInvariant()).Distinct().ToList();
        if (barcodes.Count == 0)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "No barcodes", "Provide at least one barcode.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            bool itemExists = await db.LibraryItems.AnyAsync(i => i.Id == itemId, ct);
            if (!itemExists) { return ServiceOutcome.Fail(404, "ITEM_NOT_FOUND", "Not found", "Library book not found."); }

            var added = barcodes.Select(bc => new LibraryCopy
            {
                TenantId = tenantId,
                LibraryItemId = itemId,
                Barcode = bc,
                Status = CopyStatus.Available
            }).ToList();
            db.LibraryCopies.AddRange(added);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ServiceOutcome.Created($"/api/v1/library/items/{itemId}/copies", added);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_BARCODE", "Duplicate barcode", "One or more barcodes already exist in your library catalog.");
        }
    }

    // ─── LIBRARY LOANS & FINES ──────────────────────────────────────────────

    public async Task<ServiceOutcome> ListLibraryLoansAsync(string? status, Guid? borrowerUserId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        bool isManager = authz.HasPermission(PermissionCodes.CampusLibraryManage);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        DateTimeOffset now = clock.UtcNow;
        var query = db.LibraryLoans.AsNoTracking().AsQueryable();

        if (!isManager) { query = query.Where(l => l.BorrowerUserId == session.UserId); }
        else if (borrowerUserId.HasValue) { query = query.Where(l => l.BorrowerUserId == borrowerUserId.Value); }

        string norm = (status ?? string.Empty).Trim().ToLowerInvariant();
        if (norm == "active") { query = query.Where(l => l.ReturnedAtUtc == null); }
        else if (norm == "overdue") { query = query.Where(l => l.ReturnedAtUtc == null && l.DueAtUtc < now); }
        else if (norm == "returned") { query = query.Where(l => l.ReturnedAtUtc != null); }

        var loans = await query.OrderByDescending(l => l.IssuedAtUtc).Take(200).ToListAsync(ct);
        var copyIds = loans.Select(l => l.LibraryCopyId).Distinct().ToList();
        var copies = await db.LibraryCopies.AsNoTracking().Where(c => copyIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        var itemIds = copies.Values.Select(c => c.LibraryItemId).Distinct().ToList();
        var items = await db.LibraryItems.AsNoTracking().Where(i => itemIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);

        return ServiceOutcome.Ok(loans.Select(l =>
        {
            copies.TryGetValue(l.LibraryCopyId, out var copy);
            LibraryItem? item = copy is not null && items.TryGetValue(copy.LibraryItemId, out var it) ? it : null;
            return new
            {
                l.Id,
                l.LibraryCopyId,
                barcode = copy?.Barcode,
                bookTitle = item?.Title,
                bookAuthor = item?.Author,
                l.BorrowerUserId,
                l.BorrowerType,
                l.BorrowerEntityId,
                l.IssuedAtUtc,
                l.DueAtUtc,
                l.ReturnedAtUtc,
                l.RenewalCount,
                l.FineAmount,
                l.FineStatus,
                isOverdue = l.ReturnedAtUtc == null && l.DueAtUtc < now
            };
        }));
    }

    public async Task<ServiceOutcome> IssueLoanAsync(IssueLoanRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusLibraryManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        string borrowerType = string.Equals(req.BorrowerType, "Employee", StringComparison.OrdinalIgnoreCase) ? "Employee" : "Student";

        if (req.BorrowerEntityId.HasValue)
        {
            if (borrowerType == "Student")
            {
                var student = await studentPort.GetStudentByIdAsync(tenantId, req.BorrowerEntityId.Value, ct);
                if (student is null) { return ServiceOutcome.Fail(404, "STUDENT_NOT_FOUND", "Student not found", "Referenced student does not exist in this institution."); }
            }
            else
            {
                var emp = await employeePort.GetEmployeeByIdAsync(tenantId, req.BorrowerEntityId.Value, ct);
                if (emp is null) { return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Employee not found", "Referenced employee does not exist in this institution."); }
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var copy = await db.LibraryCopies.FirstOrDefaultAsync(c => c.Id == req.LibraryCopyId, ct);
        if (copy is null) { return ServiceOutcome.Fail(404, "COPY_NOT_FOUND", "Not found", "Book copy not found."); }
        if (copy.Status != CopyStatus.Available)
        {
            return ServiceOutcome.Fail(409, "BOOK_COPY_UNAVAILABLE", "Unavailable", "Only available copies may be issued.");
        }

        var policy = await db.LibraryPolicies.AsNoTracking().FirstOrDefaultAsync(ct) ?? new LibraryPolicy { TenantId = tenantId };
        int maxBooks = borrowerType == "Employee" ? policy.MaxBooksPerEmployee : policy.MaxBooksPerStudent;
        int currentOpen = await db.LibraryLoans.CountAsync(l => l.BorrowerUserId == req.BorrowerUserId && l.ReturnedAtUtc == null, ct);
        if (currentOpen >= maxBooks)
        {
            return ServiceOutcome.Fail(409, "BORROW_LIMIT_REACHED", "Borrow limit reached", $"Borrower already has {currentOpen} active loan(s) (limit {maxBooks}).");
        }

        copy.Status = CopyStatus.Issued;
        DateTimeOffset now = clock.UtcNow;
        int loanDays = Math.Clamp(req.LoanDays ?? policy.StandardLoanDays, 1, 180);
        var loan = new LibraryLoan
        {
            TenantId = tenantId,
            LibraryCopyId = copy.Id,
            BorrowerUserId = req.BorrowerUserId,
            BorrowerType = borrowerType,
            BorrowerEntityId = req.BorrowerEntityId,
            IssuedAtUtc = now,
            DueAtUtc = now.AddDays(loanDays)
        };
        db.LibraryLoans.Add(loan);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "campus.library_loan_issued", "library_loan", loan.Id.ToString("D"), "succeeded", copy.Barcode, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/library/loans/{loan.Id}", loan);
    }

    public async Task<ServiceOutcome> RenewLoanAsync(Guid loanId, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusLibraryManage);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var loan = await db.LibraryLoans.FirstOrDefaultAsync(l => l.Id == loanId, ct);
        if (loan is null) { return ServiceOutcome.Fail(404, "LOAN_NOT_FOUND", "Not found", "Loan not found."); }

        try { LibraryFineCalculator.EnsureCanRenew(loan.RenewalCount, loan.ReturnedAtUtc); }
        catch (DomainException ex)
        {
            string code = ex.ErrorCode == "RENEWAL_LIMIT_REACHED" ? "MAX_RENEWALS_REACHED" : ex.ErrorCode;
            return ServiceOutcome.Fail(409, code, "Cannot renew", ex.Message);
        }

        var policy = await db.LibraryPolicies.AsNoTracking().FirstOrDefaultAsync(ct);
        loan.RenewalCount++;
        loan.DueAtUtc = loan.DueAtUtc.AddDays(policy?.StandardLoanDays ?? 14);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(session.ActiveTenantId, null, session.UserId, "user", "campus.library_loan_renewed", "library_loan", loan.Id.ToString("D"), "succeeded", $"renewal={loan.RenewalCount}", correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(loan);
    }

    public async Task<ServiceOutcome> ReturnLoanAsync(Guid loanId, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusLibraryManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var loan = await db.LibraryLoans.FirstOrDefaultAsync(l => l.Id == loanId, ct);
        if (loan is null) { return ServiceOutcome.Fail(404, "LOAN_NOT_FOUND", "Not found", "Loan not found."); }
        if (loan.ReturnedAtUtc.HasValue) { return ServiceOutcome.Fail(409, "ALREADY_RETURNED", "Already returned", "Copy was already returned."); }

        var copy = await db.LibraryCopies.FirstAsync(c => c.Id == loan.LibraryCopyId, ct);
        var item = await db.LibraryItems.AsNoTracking().FirstAsync(i => i.Id == copy.LibraryItemId, ct);
        var policy = await db.LibraryPolicies.AsNoTracking().FirstOrDefaultAsync(ct);
        DateTimeOffset now = clock.UtcNow;

        DateTimeOffset effectiveDue = policy is not null && policy.GracePeriodDays > 0
            ? loan.DueAtUtc.AddDays(policy.GracePeriodDays)
            : loan.DueAtUtc;
        decimal rate = item.DailyFineRate > 0m ? item.DailyFineRate : (policy?.DailyFineRate ?? 0m);
        decimal fine = LibraryFineCalculator.CalculateOverdueFine(effectiveDue, now, rate);
        if (policy is not null && policy.MaxFineAmount > 0m && fine > policy.MaxFineAmount)
        {
            fine = policy.MaxFineAmount;
        }

        loan.ReturnedAtUtc = now;
        loan.FineAmount = fine;
        loan.FineStatus = fine > 0m ? "Assessed" : "None";
        copy.Status = CopyStatus.Available;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        string? outboxType = fine > 0m ? "LibraryFineAssessed" : null;
        string? outboxJson = fine > 0m
            ? JsonSerializer.Serialize(new
            {
                eventId = Guid.CreateVersion7(),
                tenantId,
                loanId = loan.Id,
                copy.Barcode,
                itemTitle = item.Title,
                loan.BorrowerUserId,
                loan.BorrowerType,
                loan.BorrowerEntityId,
                fineAmount = fine,
                assessedAtUtc = now
            })
            : null;
        await audit.RecordAsync(tenantId, null, session.UserId, "user", "campus.library_loan_returned", "library_loan", loan.Id.ToString("D"), "succeeded", $"fine={fine}", correlationId, null, outboxEventType: outboxType, outboxPayloadJson: outboxJson, cancellationToken: ct);
        return ServiceOutcome.Ok(loan);
    }

    public async Task<ServiceOutcome> ListLibraryAuditsAsync(CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.CampusLibraryManage);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.LibraryInventoryAudits.AsNoTracking().OrderByDescending(a => a.AuditDate).Take(50).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> RecordLibraryAuditAsync(RecordLibraryAuditRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusLibraryManage);
        if (err is not null || session is null) { return err!; }
        var row = new LibraryInventoryAudit
        {
            TenantId = session.ActiveTenantId!.Value,
            AuditDate = req.AuditDate,
            TotalExpected = Math.Max(0, req.TotalExpected),
            TotalScanned = Math.Max(0, req.TotalScanned),
            MissingCount = Math.Max(0, req.TotalExpected - req.TotalScanned),
            ConductedByUserId = session.UserId,
            Notes = req.Notes?.Trim()
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.LibraryInventoryAudits.Add(row);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/library/audits", row);
    }
}
