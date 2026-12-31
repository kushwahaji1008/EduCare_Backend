using System.Globalization;
using System.Text;
using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Finance.Contracts;
using EduCare.Modules.Finance.Domain;
using EduCare.Modules.Finance.Models;
using EduCare.Modules.Finance.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Finance.Services;

public sealed class FinanceAccountingService(
    IAuthorizationPolicyContext authz,
    FinanceDbContext db,
    IAuditEventRecorder audit,
    IClock clock)
{
    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(
        IAuthorizationPolicyContext ctx, string permissionCode)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll MFA before accessing accounting.")); }
        if (!session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant.")); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }

    // ─── CHART OF ACCOUNTS ──────────────────────────────────────────────────

    public async Task<ServiceOutcome> ListAccountsAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Accounts.AsNoTracking().OrderBy(a => a.Code).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateAccountAsync(CreateAccountRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage);
        if (authErr is not null || session is null) { return authErr!; }
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid account", "Code and name are required.");
        }

        var acct = new Account
        {
            TenantId = session.ActiveTenantId!.Value,
            Code = req.Code.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            AccountType = req.AccountType,
            ParentAccountId = req.ParentAccountId,
            Description = req.Description?.Trim(),
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = session.UserId.ToString("D")
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Accounts.Add(acct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/finance/accounting/accounts", acct);
    }

    public async Task<ServiceOutcome> SeedDefaultAccountsAsync(CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var existingCodes = await db.Accounts.AsNoTracking().Select(a => a.Code).ToListAsync(ct);
        int created = 0;
        foreach (var spec in FinanceDomainRules.DefaultChartOfAccounts)
        {
            if (existingCodes.Contains(spec.Code, StringComparer.OrdinalIgnoreCase)) { continue; }
            db.Accounts.Add(new Account
            {
                TenantId = tenantId,
                Code = spec.Code,
                Name = spec.Name,
                AccountType = spec.AccountType,
                Description = spec.Description,
                IsSystem = true,
                IsActive = true,
                CreatedAtUtc = now,
                CreatedBy = session.UserId.ToString("D")
            });
            created++;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { created });
    }

    // ─── JOURNALS (DRAFTS + IMMUTABLE APPEND-ONLY POSTED + REVERSALS) ───────

    public async Task<ServiceOutcome> ListJournalsAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var posted = await db.JournalEntries.AsNoTracking().Include(j => j.Lines)
            .OrderByDescending(j => j.PostedAtUtc).Take(100).ToListAsync(ct);
        var drafts = await db.JournalDrafts.AsNoTracking().Include(d => d.Lines)
            .Where(d => d.Status == "Draft")
            .OrderByDescending(d => d.CreatedAtUtc).Take(50).ToListAsync(ct);
        return ServiceOutcome.Ok(new
        {
            posted = posted.Select(j => new
            {
                j.Id, j.EntryNumber, j.EntryDate, j.Description, j.Currency,
                j.ReferenceType, j.ReferenceId, j.ReversalOfJournalEntryId,
                status = "Posted", j.PostedByUserId, j.PostedAtUtc, j.Lines
            }),
            drafts
        });
    }

    public async Task<ServiceOutcome> GetJournalAsync(Guid id, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var posted = await db.JournalEntries.AsNoTracking().Include(j => j.Lines).FirstOrDefaultAsync(j => j.Id == id, ct);
        if (posted is not null)
        {
            return ServiceOutcome.Ok(new { status = "Posted", entry = posted });
        }
        var draft = await db.JournalDrafts.AsNoTracking().Include(d => d.Lines).FirstOrDefaultAsync(d => d.Id == id, ct);
        if (draft is not null)
        {
            return ServiceOutcome.Ok(new { status = draft.Status, draft });
        }
        return ServiceOutcome.Fail(404, "JOURNAL_NOT_FOUND", "Not found", "Journal entry not found.");
    }

    public async Task<ServiceOutcome> CreateOrPostJournalAsync(PostJournalRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        if (req.SaveAsDraft)
        {
            var draft = new JournalDraft
            {
                TenantId = tenantId,
                DraftNumber = $"DRF-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
                EntryDate = req.EntryDate,
                Description = req.Description.Trim(),
                Currency = req.Currency.Trim().ToUpperInvariant(),
                ReferenceType = req.ReferenceType.Trim(),
                ReferenceId = req.ReferenceId.Trim(),
                Status = "Draft",
                CreatedByUserId = session.UserId,
                CreatedAtUtc = now
            };
            foreach (var line in req.Lines)
            {
                draft.Lines.Add(new JournalDraftLine
                {
                    TenantId = tenantId,
                    JournalDraftId = draft.Id,
                    AccountId = line.AccountId,
                    DebitAmount = Math.Max(0m, decimal.Round(line.DebitAmount, 4)),
                    CreditAmount = Math.Max(0m, decimal.Round(line.CreditAmount, 4)),
                    Memo = line.Memo?.Trim()
                });
            }
            await using var dtx = await db.Database.BeginTransactionAsync(ct);
            db.JournalDrafts.Add(draft);
            await db.SaveChangesAsync(ct);
            await dtx.CommitAsync(ct);
            return ServiceOutcome.Created($"/api/v1/finance/accounting/journals/{draft.Id}", draft);
        }

        try
        {
            DoubleEntryJournalValidator.ValidateBalanced(req.Lines);
        }
        catch (DomainException ex)
        {
            string code = ex.ErrorCode == "UNBALANCED_JOURNAL" ? "JOURNAL_UNBALANCED" : ex.ErrorCode;
            return ServiceOutcome.Fail(400, code, "Invalid journal entry", ex.Message);
        }

        var entry = new JournalEntry
        {
            TenantId = tenantId,
            EntryNumber = $"JRN-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            EntryDate = req.EntryDate,
            Description = req.Description.Trim(),
            Currency = req.Currency.Trim().ToUpperInvariant(),
            ReferenceType = req.ReferenceType.Trim(),
            ReferenceId = req.ReferenceId.Trim(),
            PostedByUserId = session.UserId,
            PostedAtUtc = now
        };
        foreach (var line in req.Lines)
        {
            entry.Lines.Add(new JournalEntryLine
            {
                TenantId = tenantId, JournalEntryId = entry.Id, AccountId = line.AccountId,
                DebitAmount = decimal.Round(line.DebitAmount, 4), CreditAmount = decimal.Round(line.CreditAmount, 4), Memo = line.Memo?.Trim()
            });
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.JournalEntries.Add(entry);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "accounting.journal_posted", "journal_entry",
            entry.Id.ToString("D"), "succeeded", entry.EntryNumber, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/finance/accounting/journals/{entry.Id}", entry);
    }

    public async Task<ServiceOutcome> PostDraftJournalAsync(Guid draftId, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var draft = await db.JournalDrafts.Include(d => d.Lines).FirstOrDefaultAsync(d => d.Id == draftId, ct);
        if (draft is null) { return ServiceOutcome.Fail(404, "JOURNAL_NOT_FOUND", "Not found", "Draft journal not found."); }
        if (draft.Status != "Draft") { return ServiceOutcome.Fail(409, "JOURNAL_ALREADY_POSTED", "Already posted", "This draft journal has already been posted."); }

        var inputs = draft.Lines.Select(l => new JournalLineInput(l.AccountId, l.DebitAmount, l.CreditAmount, l.Memo)).ToList();
        try
        {
            DoubleEntryJournalValidator.ValidateBalanced(inputs);
        }
        catch (DomainException ex)
        {
            string code = ex.ErrorCode == "UNBALANCED_JOURNAL" ? "JOURNAL_UNBALANCED" : ex.ErrorCode;
            return ServiceOutcome.Fail(400, code, "Unbalanced journal", ex.Message);
        }

        var entry = new JournalEntry
        {
            TenantId = tenantId,
            EntryNumber = $"JRN-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            EntryDate = draft.EntryDate,
            Description = draft.Description,
            Currency = draft.Currency,
            ReferenceType = draft.ReferenceType,
            ReferenceId = draft.ReferenceId,
            PostedByUserId = session.UserId,
            PostedAtUtc = now
        };
        foreach (var l in draft.Lines)
        {
            entry.Lines.Add(new JournalEntryLine
            {
                TenantId = tenantId, JournalEntryId = entry.Id, AccountId = l.AccountId,
                DebitAmount = l.DebitAmount, CreditAmount = l.CreditAmount, Memo = l.Memo
            });
        }
        db.JournalEntries.Add(entry);
        draft.Status = "Posted";
        draft.PostedJournalEntryId = entry.Id;
        draft.UpdatedAtUtc = now;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "accounting.journal_posted", "journal_entry",
            entry.Id.ToString("D"), "succeeded", entry.EntryNumber, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(entry);
    }

    public async Task<ServiceOutcome> ReverseJournalAsync(Guid journalId, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var original = await db.JournalEntries.AsNoTracking().Include(j => j.Lines).FirstOrDefaultAsync(j => j.Id == journalId, ct);
        if (original is null) { return ServiceOutcome.Fail(404, "JOURNAL_NOT_FOUND", "Not found", "Posted journal entry not found."); }
        bool alreadyReversed = await db.JournalEntries.AsNoTracking().AnyAsync(j => j.ReversalOfJournalEntryId == journalId, ct);
        if (alreadyReversed) { return ServiceOutcome.Fail(409, "JOURNAL_ALREADY_REVERSED", "Already reversed", "This journal entry already has a reversal entry."); }

        var reversal = new JournalEntry
        {
            TenantId = tenantId,
            EntryNumber = $"REV-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            EntryDate = DateOnly.FromDateTime(now.UtcDateTime),
            Description = $"Reversal of {original.EntryNumber}",
            Currency = original.Currency,
            ReferenceType = "JournalReversal",
            ReferenceId = original.EntryNumber,
            ReversalOfJournalEntryId = original.Id,
            PostedByUserId = session.UserId,
            PostedAtUtc = now
        };
        foreach (var line in original.Lines)
        {
            reversal.Lines.Add(new JournalEntryLine
            {
                TenantId = tenantId, JournalEntryId = reversal.Id, AccountId = line.AccountId,
                DebitAmount = line.CreditAmount, CreditAmount = line.DebitAmount, Memo = $"Reversal: {line.Memo}"
            });
        }
        db.JournalEntries.Add(reversal);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "accounting.journal_reversed", "journal_entry",
            reversal.Id.ToString("D"), "succeeded", original.EntryNumber, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(reversal);
    }

    // ─── VENDORS & EXPENSES (APPROVAL + PAY JOURNAL) ────────────────────────

    public async Task<ServiceOutcome> ListVendorsAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Vendors.AsNoTracking().OrderBy(v => v.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateVendorAsync(CreateVendorRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect);
        if (authErr is not null || session is null) { return authErr!; }
        if (string.IsNullOrWhiteSpace(req.Name))
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid vendor", "Vendor name is required.");
        }

        var vendor = new Vendor
        {
            TenantId = session.ActiveTenantId!.Value,
            Name = req.Name.Trim(),
            ContactEmail = req.ContactEmail?.Trim(),
            TaxIdentifier = req.TaxIdentifier?.Trim(),
            Phone = req.Phone?.Trim(),
            Address = req.Address?.Trim(),
            Notes = req.Notes?.Trim(),
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = session.UserId.ToString("D")
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Vendors.Add(vendor);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/finance/accounting/vendors/{vendor.Id}", vendor);
    }

    public async Task<ServiceOutcome> ListExpensesAsync(string? status, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.Expenses.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) { q = q.Where(e => e.Status == status.Trim()); }
        return ServiceOutcome.Ok(await q.OrderByDescending(e => e.ExpenseDate).Take(150).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateExpenseAsync(CreateExpenseRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect);
        if (authErr is not null || session is null) { return authErr!; }
        var validation = new CreateExpenseValidator().Validate(req);
        if (!validation.IsValid)
        {
            return ServiceOutcome.Fail(400, "INVALID_AMOUNT", "Invalid expense", string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }

        var expense = new Expense
        {
            TenantId = session.ActiveTenantId!.Value,
            BranchId = req.BranchId,
            VendorId = req.VendorId,
            ExpenseAccountId = req.ExpenseAccountId,
            Category = req.Category.Trim(),
            Description = req.Description.Trim(),
            Currency = req.Currency.Trim().ToUpperInvariant(),
            Amount = decimal.Round(req.Amount, 4),
            ExpenseDate = req.ExpenseDate,
            BillObjectKey = req.BillObjectKey?.Trim(),
            Status = ExpenseStatuses.PendingApproval,
            RecordedByUserId = session.UserId,
            RecordedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Expenses.Add(expense);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/finance/accounting/expenses/{expense.Id}", expense);
    }

    public async Task<ServiceOutcome> ApproveExpenseAsync(Guid expenseId, DecideApprovalRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceApprove);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exp = await db.Expenses.FirstOrDefaultAsync(e => e.Id == expenseId, ct);
        if (exp is null) { return ServiceOutcome.Fail(404, "EXPENSE_NOT_FOUND", "Not found", "Expense not found."); }
        if (exp.Status != ExpenseStatuses.PendingApproval)
        {
            return ServiceOutcome.Fail(409, "EXPENSE_ALREADY_DECIDED", "Already decided", "This expense is no longer pending approval.");
        }
        if (FinanceDomainRules.IsMakerCheckerViolation(exp.RecordedByUserId, session.UserId))
        {
            return ServiceOutcome.Fail(403, "MAKER_CHECKER_VIOLATION", "Denied", "Expense creator cannot approve or reject their own expense.");
        }

        exp.Status = req.Approve ? ExpenseStatuses.Approved : ExpenseStatuses.Rejected;
        exp.ApprovedByUserId = session.UserId;
        exp.DecisionNotes = req.Remarks?.Trim();
        exp.ApprovedAtUtc = clock.UtcNow;
        exp.UpdatedAtUtc = exp.ApprovedAtUtc;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, exp.BranchId, session.UserId, "user", "accounting.expense_decided",
            "expense", expenseId.ToString("D"), "succeeded", exp.Status, correlationId, null,
            outboxEventType: req.Approve ? "finance.expense.approved" : null,
            outboxPayloadJson: req.Approve ? JsonSerializer.Serialize(new { tenantId, expenseId, exp.Amount }) : null,
            cancellationToken: ct);
        return ServiceOutcome.Ok(exp);
    }

    public async Task<ServiceOutcome> PayExpenseAsync(Guid expenseId, PayExpenseRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exp = await db.Expenses.FirstOrDefaultAsync(e => e.Id == expenseId, ct);
        if (exp is null) { return ServiceOutcome.Fail(404, "EXPENSE_NOT_FOUND", "Not found", "Expense not found."); }
        if (exp.Status != ExpenseStatuses.Approved)
        {
            return ServiceOutcome.Fail(409, "EXPENSE_NOT_APPROVED", "Not approved", "Only approved expenses can be marked paid.");
        }

        var expAcct = exp.ExpenseAccountId.HasValue
            ? await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == exp.ExpenseAccountId.Value, ct)
            : await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Code == "5000", ct);
        var payAcct = req.PaymentAccountId.HasValue
            ? await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == req.PaymentAccountId.Value, ct)
            : await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Code == "1010" || a.Code == "1000", ct);

        if (expAcct is not null && payAcct is not null)
        {
            var entry = new JournalEntry
            {
                TenantId = tenantId,
                EntryNumber = $"EXP-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
                EntryDate = req.PaidDate ?? DateOnly.FromDateTime(now.UtcDateTime),
                Description = $"Expense payment: {exp.Description}",
                Currency = exp.Currency,
                ReferenceType = "ExpensePayment",
                ReferenceId = exp.Id.ToString("D"),
                PostedByUserId = session.UserId,
                PostedAtUtc = now
            };
            entry.Lines.Add(new JournalEntryLine { TenantId = tenantId, JournalEntryId = entry.Id, AccountId = expAcct.Id, DebitAmount = exp.Amount, CreditAmount = 0m, Memo = exp.Category });
            entry.Lines.Add(new JournalEntryLine { TenantId = tenantId, JournalEntryId = entry.Id, AccountId = payAcct.Id, DebitAmount = 0m, CreditAmount = exp.Amount, Memo = req.PaymentReference });
            db.JournalEntries.Add(entry);
            exp.JournalEntryId = entry.Id;
        }

        exp.Status = ExpenseStatuses.Paid;
        exp.PaymentAccountId = req.PaymentAccountId ?? payAcct?.Id;
        exp.PaymentReference = req.PaymentReference?.Trim();
        exp.PaidAtUtc = now;
        exp.UpdatedAtUtc = now;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, exp.BranchId, session.UserId, "user", "accounting.expense_paid",
            "expense", expenseId.ToString("D"), "succeeded", exp.PaymentReference, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(exp);
    }

    // ─── REPORTS (TRIAL BALANCE, P&L, BALANCE SHEET, FEES, DUES + CSV) ──────

    public async Task<ServiceOutcome> GetTrialBalanceAsync(DateOnly? from, DateOnly? to, string? format, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var accounts = await db.Accounts.AsNoTracking().OrderBy(a => a.Code).ToListAsync(ct);
        var entryQuery = db.JournalEntries.AsNoTracking().AsQueryable();
        if (from.HasValue) { entryQuery = entryQuery.Where(e => e.EntryDate >= from.Value); }
        if (to.HasValue) { entryQuery = entryQuery.Where(e => e.EntryDate <= to.Value); }
        var entryIds = await entryQuery.Select(e => e.Id).ToListAsync(ct);
        var lines = await db.JournalEntryLines.AsNoTracking().Where(l => entryIds.Contains(l.JournalEntryId)).ToListAsync(ct);

        var rows = accounts.Select(a =>
        {
            decimal debit = lines.Where(l => l.AccountId == a.Id).Sum(l => l.DebitAmount);
            decimal credit = lines.Where(l => l.AccountId == a.Id).Sum(l => l.CreditAmount);
            return new { a.Id, a.Code, a.Name, accountType = a.AccountType.ToString(), totalDebit = debit, totalCredit = credit, net = debit - credit };
        }).ToList();

        if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            var sb = new StringBuilder();
            sb.AppendLine("Code,Name,Type,TotalDebit,TotalCredit,Net");
            foreach (var r in rows)
            {
                sb.AppendLine(string.Join(",",
                    FinanceDomainRules.CsvEscape(r.Code),
                    FinanceDomainRules.CsvEscape(r.Name),
                    FinanceDomainRules.CsvEscape(r.accountType),
                    r.totalDebit.ToString("0.00", CultureInfo.InvariantCulture),
                    r.totalCredit.ToString("0.00", CultureInfo.InvariantCulture),
                    r.net.ToString("0.00", CultureInfo.InvariantCulture)));
            }
            return ServiceOutcome.File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", "trial-balance.csv");
        }

        decimal totalDr = rows.Sum(r => r.totalDebit);
        decimal totalCr = rows.Sum(r => r.totalCredit);
        return ServiceOutcome.Ok(new { from, to, totalDebits = totalDr, totalCredits = totalCr, isBalanced = totalDr == totalCr, rows });
    }

    public async Task<ServiceOutcome> GetIncomeExpenditureAsync(DateOnly? from, DateOnly? to, string? format, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var payQuery = db.Payments.AsNoTracking()
            .Where(p => p.Status == PaymentStatuses.Posted || p.Status == PaymentStatuses.PartiallyRefunded || p.Status == PaymentStatuses.Refunded);
        var refQuery = db.FeeRefunds.AsNoTracking().Where(r => r.Status == RefundStatuses.Approved || r.Status == RefundStatuses.Executed);
        var expQuery = db.Expenses.AsNoTracking().Where(e => e.Status != ExpenseStatuses.Rejected);

        if (from.HasValue)
        {
            var fromUtc = new DateTimeOffset(from.Value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            payQuery = payQuery.Where(p => p.ReceivedAtUtc >= fromUtc);
            refQuery = refQuery.Where(r => r.DecidedAtUtc >= fromUtc);
            expQuery = expQuery.Where(e => e.ExpenseDate >= from.Value);
        }
        if (to.HasValue)
        {
            var toUtc = new DateTimeOffset(to.Value.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
            payQuery = payQuery.Where(p => p.ReceivedAtUtc <= toUtc);
            refQuery = refQuery.Where(r => r.DecidedAtUtc <= toUtc);
            expQuery = expQuery.Where(e => e.ExpenseDate <= to.Value);
        }

        decimal collected = await payQuery.SumAsync(p => p.Amount, ct);
        decimal refunded = await refQuery.SumAsync(r => r.Amount, ct);
        decimal expenses = await expQuery.SumAsync(e => e.Amount, ct);
        decimal netIncome = collected - refunded;
        decimal surplus = netIncome - expenses;

        if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            var sb = new StringBuilder();
            sb.AppendLine("LineItem,Amount");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Gross Fee Collections,{collected:0.00}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Approved Refunds,{refunded:0.00}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Net Income,{netIncome:0.00}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Total Expenses,{expenses:0.00}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Surplus Or Deficit,{surplus:0.00}");
            return ServiceOutcome.File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", "profit-and-loss.csv");
        }

        return ServiceOutcome.Ok(new
        {
            from,
            to,
            grossFeeCollections = collected,
            approvedRefunds = refunded,
            netIncome,
            totalExpenses = expenses,
            surplusOrDeficit = surplus
        });
    }

    public async Task<ServiceOutcome> GetBalanceSheetAsync(DateOnly? asOf, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var accounts = await db.Accounts.AsNoTracking().ToListAsync(ct);
        var entryQuery = db.JournalEntries.AsNoTracking().AsQueryable();
        if (asOf.HasValue) { entryQuery = entryQuery.Where(e => e.EntryDate <= asOf.Value); }
        var entryIds = await entryQuery.Select(e => e.Id).ToListAsync(ct);
        var lines = await db.JournalEntryLines.AsNoTracking().Where(l => entryIds.Contains(l.JournalEntryId)).ToListAsync(ct);

        decimal SumType(AccountType type, bool debitNormal) => accounts
            .Where(a => a.AccountType == type)
            .Sum(a =>
            {
                decimal dr = lines.Where(l => l.AccountId == a.Id).Sum(l => l.DebitAmount);
                decimal cr = lines.Where(l => l.AccountId == a.Id).Sum(l => l.CreditAmount);
                return debitNormal ? dr - cr : cr - dr;
            });

        decimal assets = SumType(AccountType.Asset, true);
        decimal liabilities = SumType(AccountType.Liability, false);
        decimal equity = SumType(AccountType.Equity, false);
        decimal surplus = SumType(AccountType.Income, false) - SumType(AccountType.Expense, true);
        return ServiceOutcome.Ok(new
        {
            asOf,
            assets,
            liabilities,
            equity,
            retainedSurplus = surplus,
            totalLiabilitiesAndEquity = liabilities + equity + surplus,
            isBalanced = assets == (liabilities + equity + surplus)
        });
    }

    public async Task<ServiceOutcome> GetOutstandingDuesReportAsync(Guid? branchId, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead);
        if (authErr is not null) { return authErr; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.FeeInvoices.AsNoTracking()
            .Include(i => i.Items).Include(i => i.Concessions).Include(i => i.Allocations).Include(i => i.Fines)
            .Where(i => !i.IsVoided);
        if (branchId.HasValue) { q = q.Where(i => i.BranchId == branchId.Value); }
        var invoices = await q.ToListAsync(ct);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var rows = invoices
            .Select(i => new { i.Id, i.StudentId, i.BranchId, i.InvoiceNumber, i.DueDate, i.Currency, balance = InvoiceBalanceCalculator.Derive(i) })
            .Where(x => x.balance.OutstandingBalance > 0m)
            .OrderBy(x => x.DueDate)
            .Select(x => new { x.Id, x.StudentId, x.BranchId, x.InvoiceNumber, x.DueDate, x.Currency, isOverdue = x.DueDate < today, outstanding = x.balance.OutstandingBalance })
            .ToList();

        return ServiceOutcome.Ok(new { totalOutstanding = rows.Sum(r => r.outstanding), count = rows.Count, rows });
    }
}
