using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.Modules.Finance.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Modules.Finance.Persistence;

public sealed class FinanceDbContext(
    DbContextOptions<FinanceDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCoreDbContextBase(options, clock, currentActor)
{
    public DbSet<FeeCategory> FeeCategories => Set<FeeCategory>();
    public DbSet<FeeStructure> FeeStructures => Set<FeeStructure>();
    public DbSet<FeeStructureItem> FeeStructureItems => Set<FeeStructureItem>();
    public DbSet<FeeInvoice> FeeInvoices => Set<FeeInvoice>();
    public DbSet<FeeInvoiceItem> FeeInvoiceItems => Set<FeeInvoiceItem>();
    public DbSet<FeeConcession> FeeConcessions => Set<FeeConcession>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<PaymentGatewayEvent> PaymentGatewayEvents => Set<PaymentGatewayEvent>();
    public DbSet<FeeReceipt> FeeReceipts => Set<FeeReceipt>();
    public DbSet<FeeRefund> FeeRefunds => Set<FeeRefund>();
    public DbSet<FeeLedgerEntry> FeeLedgerEntries => Set<FeeLedgerEntry>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<JournalEntryLine> JournalEntryLines => Set<JournalEntryLine>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<Expense> Expenses => Set<Expense>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FeeCategory>(b => { b.ToTable("fee_categories"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_fee_categories_tenant_id"); b.Property(x => x.Code).HasMaxLength(40).IsRequired(); b.Property(x => x.Name).HasMaxLength(120).IsRequired(); b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique(); });
        modelBuilder.Entity<FeeStructure>(b => { b.ToTable("fee_structures"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_fee_structures_tenant_id"); b.Property(x => x.Code).HasMaxLength(40).IsRequired(); b.Property(x => x.Name).HasMaxLength(160).IsRequired(); b.Property(x => x.Currency).HasMaxLength(3).IsRequired(); b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique(); });
        modelBuilder.Entity<FeeStructureItem>(b => { b.ToTable("fee_structure_items"); b.HasKey(x => x.Id); b.Property(x => x.Label).HasMaxLength(160).IsRequired(); b.HasOne<FeeStructure>().WithMany(x => x.Items).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.FeeStructureId }).OnDelete(DeleteBehavior.Cascade); b.HasOne<FeeCategory>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.FeeCategoryId }).OnDelete(DeleteBehavior.Restrict); });
        modelBuilder.Entity<FeeInvoice>(b => { b.ToTable("fee_invoices"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_fee_invoices_tenant_id"); b.Property(x => x.InvoiceNumber).HasMaxLength(64).IsRequired(); b.Property(x => x.Currency).HasMaxLength(3).IsRequired(); b.Property(x => x.VoidReason).HasMaxLength(500); b.HasIndex(x => new { x.TenantId, x.InvoiceNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.StudentId }); });
        modelBuilder.Entity<FeeInvoiceItem>(b => { b.ToTable("fee_invoice_items"); b.HasKey(x => x.Id); b.Property(x => x.Description).HasMaxLength(200).IsRequired(); b.HasOne<FeeInvoice>().WithMany(x => x.Items).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.FeeInvoiceId }).OnDelete(DeleteBehavior.Cascade); });
        modelBuilder.Entity<FeeConcession>(b => { b.ToTable("fee_concessions"); b.HasKey(x => x.Id); b.Property(x => x.ConcessionType).HasMaxLength(40).IsRequired(); b.Property(x => x.Reason).HasMaxLength(1000).IsRequired(); b.Property(x => x.Status).HasMaxLength(24).IsRequired(); b.HasOne<FeeInvoice>().WithMany(x => x.Concessions).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.FeeInvoiceId }).OnDelete(DeleteBehavior.Restrict); });
        modelBuilder.Entity<Payment>(b => { b.ToTable("payments"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_payments_tenant_id"); b.Property(x => x.Method).HasConversion<string>().HasMaxLength(24).IsRequired(); b.Property(x => x.Currency).HasMaxLength(3).IsRequired(); b.Property(x => x.IdempotencyKey).HasMaxLength(128).IsRequired(); b.Property(x => x.ProviderName).HasMaxLength(40); b.Property(x => x.ProviderReference).HasMaxLength(128); b.Property(x => x.ExternalReference).HasMaxLength(128); b.Property(x => x.Status).HasMaxLength(32).IsRequired(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); });
        modelBuilder.Entity<PaymentAllocation>(b => { b.ToTable("payment_allocations"); b.HasKey(x => x.Id); b.HasOne<Payment>().WithMany(x => x.Allocations).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.PaymentId }).OnDelete(DeleteBehavior.Restrict); b.HasOne<FeeInvoice>().WithMany(x => x.Allocations).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.FeeInvoiceId }).OnDelete(DeleteBehavior.Restrict); });
        modelBuilder.Entity<PaymentGatewayEvent>(b => { b.ToTable("payment_gateway_events"); b.HasKey(x => x.Id); b.Property(x => x.ProviderName).HasMaxLength(40).IsRequired(); b.Property(x => x.ProviderEventId).HasMaxLength(128).IsRequired(); b.Property(x => x.EventType).HasMaxLength(80).IsRequired(); b.Property(x => x.PayloadJson).HasColumnType("jsonb").IsRequired(); b.HasIndex(x => new { x.ProviderName, x.ProviderEventId }).IsUnique(); });
        modelBuilder.Entity<FeeReceipt>(b => { b.ToTable("fee_receipts"); b.HasKey(x => x.Id); b.Property(x => x.ReceiptNumber).HasMaxLength(64).IsRequired(); b.Property(x => x.Status).HasMaxLength(24).IsRequired(); b.Property(x => x.CancellationReason).HasMaxLength(500); b.HasIndex(x => new { x.TenantId, x.ReceiptNumber }).IsUnique(); b.HasOne<Payment>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.PaymentId }).OnDelete(DeleteBehavior.Restrict); });
        modelBuilder.Entity<FeeRefund>(b => { b.ToTable("fee_refunds"); b.HasKey(x => x.Id); b.Property(x => x.Currency).HasMaxLength(3).IsRequired(); b.Property(x => x.Reason).HasMaxLength(1000).IsRequired(); b.Property(x => x.Status).HasMaxLength(24).IsRequired(); b.Property(x => x.ProviderRefundReference).HasMaxLength(128); b.HasOne<Payment>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.PaymentId }).OnDelete(DeleteBehavior.Restrict); });
        modelBuilder.Entity<FeeLedgerEntry>(b => { b.ToTable("fee_ledger_entries"); b.HasKey(x => x.Id); b.Property(x => x.EntryType).HasMaxLength(40).IsRequired(); b.Property(x => x.ReferenceId).HasMaxLength(128).IsRequired(); b.Property(x => x.Currency).HasMaxLength(3).IsRequired(); b.HasIndex(x => new { x.TenantId, x.StudentId, x.OccurredAtUtc }); });
        modelBuilder.Entity<Account>(b => { b.ToTable("accounts"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_accounts_tenant_id"); b.Property(x => x.Code).HasMaxLength(32).IsRequired(); b.Property(x => x.Name).HasMaxLength(160).IsRequired(); b.Property(x => x.AccountType).HasConversion<string>().HasMaxLength(24).IsRequired(); b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique(); });
        modelBuilder.Entity<JournalEntry>(b => { b.ToTable("journal_entries"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_journal_entries_tenant_id"); b.Property(x => x.EntryNumber).HasMaxLength(64).IsRequired(); b.Property(x => x.Description).HasMaxLength(500).IsRequired(); b.Property(x => x.Currency).HasMaxLength(3).IsRequired(); b.Property(x => x.ReferenceType).HasMaxLength(64).IsRequired(); b.Property(x => x.ReferenceId).HasMaxLength(128).IsRequired(); b.HasIndex(x => new { x.TenantId, x.EntryNumber }).IsUnique(); });
        modelBuilder.Entity<JournalEntryLine>(b => { b.ToTable("journal_entry_lines"); b.HasKey(x => x.Id); b.Property(x => x.Memo).HasMaxLength(300); b.HasOne<JournalEntry>().WithMany(x => x.Lines).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.JournalEntryId }).OnDelete(DeleteBehavior.Restrict); b.HasOne<Account>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.AccountId }).OnDelete(DeleteBehavior.Restrict); });
        modelBuilder.Entity<Vendor>(b => { b.ToTable("vendors"); b.HasKey(x => x.Id); b.Property(x => x.Name).HasMaxLength(160).IsRequired(); b.Property(x => x.ContactEmail).HasMaxLength(256); b.Property(x => x.TaxIdentifier).HasMaxLength(64); });
        modelBuilder.Entity<Expense>(b => { b.ToTable("expenses"); b.HasKey(x => x.Id); b.Property(x => x.Category).HasMaxLength(80).IsRequired(); b.Property(x => x.Description).HasMaxLength(500).IsRequired(); b.Property(x => x.Currency).HasMaxLength(3).IsRequired(); b.HasIndex(x => new { x.TenantId, x.ExpenseDate }); });
        base.OnModelCreating(modelBuilder);
    }
}
