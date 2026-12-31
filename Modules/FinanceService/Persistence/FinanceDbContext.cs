using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Finance.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Finance.Persistence;

public sealed class FinanceDbContext(
    DbContextOptions<FinanceDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCareDbContextBase(options, clock, currentActor)
{
    public DbSet<FeeCategory> FeeCategories => Set<FeeCategory>();
    public DbSet<FeeStructure> FeeStructures => Set<FeeStructure>();
    public DbSet<FeeStructureItem> FeeStructureItems => Set<FeeStructureItem>();
    public DbSet<StudentFeeAssignment> StudentFeeAssignments => Set<StudentFeeAssignment>();
    public DbSet<FeeInvoice> FeeInvoices => Set<FeeInvoice>();
    public DbSet<FeeInvoiceItem> FeeInvoiceItems => Set<FeeInvoiceItem>();
    public DbSet<FeeInvoiceFine> FeeInvoiceFines => Set<FeeInvoiceFine>();
    public DbSet<FeeConcession> FeeConcessions => Set<FeeConcession>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<PaymentGatewayEvent> PaymentGatewayEvents => Set<PaymentGatewayEvent>();
    public DbSet<FeeReceipt> FeeReceipts => Set<FeeReceipt>();
    public DbSet<FeeRefund> FeeRefunds => Set<FeeRefund>();
    public DbSet<FeeLedgerEntry> FeeLedgerEntries => Set<FeeLedgerEntry>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<JournalDraft> JournalDrafts => Set<JournalDraft>();
    public DbSet<JournalDraftLine> JournalDraftLines => Set<JournalDraftLine>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<JournalEntryLine> JournalEntryLines => Set<JournalEntryLine>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<Expense> Expenses => Set<Expense>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FeeCategory>(b =>
        {
            b.ToTable("fee_categories");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_fee_categories_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<FeeStructure>(b =>
        {
            b.ToTable("fee_structures");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_fee_structures_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);
            b.Property(x => x.ScopeType).HasMaxLength(24);
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.AcademicSessionId });
        });

        modelBuilder.Entity<FeeStructureItem>(b =>
        {
            b.ToTable("fee_structure_items");
            b.HasKey(x => x.Id);
            b.Property(x => x.Label).HasMaxLength(160).IsRequired();
            b.HasOne<FeeStructure>().WithMany(x => x.Items).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.FeeStructureId }).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<FeeCategory>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.FeeCategoryId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StudentFeeAssignment>(b =>
        {
            b.ToTable("student_fee_assignments");
            b.HasKey(x => x.Id);
            b.Property(x => x.Notes).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.StudentId, x.FeeStructureId, x.AcademicSessionId }).IsUnique();
            b.HasOne<FeeStructure>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.FeeStructureId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FeeInvoice>(b =>
        {
            b.ToTable("fee_invoices");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_fee_invoices_tenant_id");
            b.Property(x => x.InvoiceNumber).HasMaxLength(64).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.Property(x => x.VoidReason).HasMaxLength(500);
            b.Property(x => x.InvoicePdfObjectKey).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.InvoiceNumber }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.StudentId });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.DueDate });
            b.HasIndex(x => new { x.TenantId, x.StudentId, x.FeeStructureId, x.AcademicSessionId, x.InstalmentNumber });
        });

        modelBuilder.Entity<FeeInvoiceItem>(b =>
        {
            b.ToTable("fee_invoice_items");
            b.HasKey(x => x.Id);
            b.Property(x => x.Description).HasMaxLength(200).IsRequired();
            b.HasOne<FeeInvoice>().WithMany(x => x.Items).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.FeeInvoiceId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FeeInvoiceFine>(b =>
        {
            b.ToTable("fee_invoice_fines", t => t.HasCheckConstraint("ck_fee_invoice_fines_amount_positive", "amount > 0"));
            b.HasKey(x => x.Id);
            b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.FeeInvoiceId });
            b.HasOne<FeeInvoice>().WithMany(x => x.Fines).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.FeeInvoiceId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FeeConcession>(b =>
        {
            b.ToTable("fee_concessions");
            b.HasKey(x => x.Id);
            b.Property(x => x.ConcessionType).HasMaxLength(40).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.Property(x => x.DecisionNotes).HasMaxLength(1000);
            b.HasIndex(x => new { x.TenantId, x.Status });
            b.HasOne<FeeInvoice>().WithMany(x => x.Concessions).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.FeeInvoiceId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Payment>(b =>
        {
            b.ToTable("payments");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_payments_tenant_id");
            b.Property(x => x.Method).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.Property(x => x.IdempotencyKey).HasMaxLength(128).IsRequired();
            b.Property(x => x.ProviderName).HasMaxLength(40);
            b.Property(x => x.ProviderOrderId).HasMaxLength(128);
            b.Property(x => x.ProviderReference).HasMaxLength(128);
            b.Property(x => x.ExternalReference).HasMaxLength(128);
            b.Property(x => x.ReceiptObjectKey).HasMaxLength(500);
            b.Property(x => x.Notes).HasMaxLength(500);
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.ProviderOrderId });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.ReceivedAtUtc });
        });

        modelBuilder.Entity<PaymentAllocation>(b =>
        {
            b.ToTable("payment_allocations");
            b.HasKey(x => x.Id);
            b.HasOne<Payment>().WithMany(x => x.Allocations).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.PaymentId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<FeeInvoice>().WithMany(x => x.Allocations).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.FeeInvoiceId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PaymentGatewayEvent>(b =>
        {
            b.ToTable("payment_gateway_events");
            b.HasKey(x => x.Id);
            b.Property(x => x.ProviderName).HasMaxLength(40).IsRequired();
            b.Property(x => x.ProviderEventId).HasMaxLength(128).IsRequired();
            b.Property(x => x.EventType).HasMaxLength(80).IsRequired();
            b.Property(x => x.PayloadJson).HasColumnType("jsonb").IsRequired();
            b.HasIndex(x => new { x.ProviderName, x.ProviderEventId }).IsUnique();
        });

        modelBuilder.Entity<FeeReceipt>(b =>
        {
            b.ToTable("fee_receipts");
            b.HasKey(x => x.Id);
            b.Property(x => x.ReceiptNumber).HasMaxLength(64).IsRequired();
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.Property(x => x.CancellationReason).HasMaxLength(500);
            b.Property(x => x.PdfObjectKey).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.ReceiptNumber }).IsUnique();
            b.HasOne<Payment>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.PaymentId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FeeRefund>(b =>
        {
            b.ToTable("fee_refunds");
            b.HasKey(x => x.Id);
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.Property(x => x.DecisionNotes).HasMaxLength(1000);
            b.Property(x => x.ProviderRefundReference).HasMaxLength(128);
            b.HasIndex(x => new { x.TenantId, x.Status });
            b.HasOne<Payment>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.PaymentId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FeeLedgerEntry>(b =>
        {
            b.ToTable("fee_ledger_entries");
            b.HasKey(x => x.Id);
            b.Property(x => x.EntryType).HasMaxLength(40).IsRequired();
            b.Property(x => x.ReferenceId).HasMaxLength(128).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.StudentId, x.OccurredAtUtc });
        });

        modelBuilder.Entity<Account>(b =>
        {
            b.ToTable("accounts");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_accounts_tenant_id");
            b.Property(x => x.Code).HasMaxLength(32).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.Description).HasMaxLength(400);
            b.Property(x => x.AccountType).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<JournalDraft>(b =>
        {
            b.ToTable("journal_drafts");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_journal_drafts_tenant_id");
            b.Property(x => x.DraftNumber).HasMaxLength(64).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.Property(x => x.ReferenceType).HasMaxLength(64).IsRequired();
            b.Property(x => x.ReferenceId).HasMaxLength(128).IsRequired();
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.DraftNumber }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.Status });
        });

        modelBuilder.Entity<JournalDraftLine>(b =>
        {
            b.ToTable("journal_draft_lines", t => t.HasCheckConstraint("ck_journal_draft_lines_non_negative", "debit_amount >= 0 AND credit_amount >= 0"));
            b.HasKey(x => x.Id);
            b.Property(x => x.Memo).HasMaxLength(300);
            b.HasOne<JournalDraft>().WithMany(x => x.Lines).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.JournalDraftId }).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Account>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.AccountId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<JournalEntry>(b =>
        {
            b.ToTable("journal_entries");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_journal_entries_tenant_id");
            b.Property(x => x.EntryNumber).HasMaxLength(64).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.Property(x => x.ReferenceType).HasMaxLength(64).IsRequired();
            b.Property(x => x.ReferenceId).HasMaxLength(128).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.EntryNumber }).IsUnique();
        });

        modelBuilder.Entity<JournalEntryLine>(b =>
        {
            b.ToTable("journal_entry_lines");
            b.HasKey(x => x.Id);
            b.Property(x => x.Memo).HasMaxLength(300);
            b.HasOne<JournalEntry>().WithMany(x => x.Lines).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.JournalEntryId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Account>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.AccountId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Vendor>(b =>
        {
            b.ToTable("vendors");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.ContactEmail).HasMaxLength(256);
            b.Property(x => x.Phone).HasMaxLength(32);
            b.Property(x => x.Address).HasMaxLength(500);
            b.Property(x => x.TaxIdentifier).HasMaxLength(64);
            b.Property(x => x.Notes).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
        });

        modelBuilder.Entity<Expense>(b =>
        {
            b.ToTable("expenses");
            b.HasKey(x => x.Id);
            b.Property(x => x.Category).HasMaxLength(80).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.Property(x => x.BillObjectKey).HasMaxLength(500);
            b.Property(x => x.PaymentReference).HasMaxLength(128);
            b.Property(x => x.DecisionNotes).HasMaxLength(1000);
            b.HasIndex(x => new { x.TenantId, x.ExpenseDate });
            b.HasIndex(x => new { x.TenantId, x.Status });
        });

        base.OnModelCreating(modelBuilder);
    }
}
