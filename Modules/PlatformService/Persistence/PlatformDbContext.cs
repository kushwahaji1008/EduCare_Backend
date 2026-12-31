using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Platform.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Platform.Persistence;

public sealed class PlatformDbContext(
    DbContextOptions<PlatformDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCareDbContextBase(options, clock, currentActor)
{
    public DbSet<FeatureCatalogItem> FeatureCatalog => Set<FeatureCatalogItem>();
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<PlanFeature> PlanFeatures => Set<PlanFeature>();
    public DbSet<TenantFeatureOverride> TenantFeatureOverrides => Set<TenantFeatureOverride>();
    public DbSet<SubscriptionAddon> SubscriptionAddons => Set<SubscriptionAddon>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantSettings> TenantSettings => Set<TenantSettings>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<TenantOnboardingStep> TenantOnboardingSteps => Set<TenantOnboardingStep>();
    public DbSet<TenantSubscription> TenantSubscriptions => Set<TenantSubscription>();
    public DbSet<FeatureEntitlement> FeatureEntitlements => Set<FeatureEntitlement>();
    public DbSet<TenantUsage> TenantUsages => Set<TenantUsage>();
    public DbSet<SubscriptionInvoice> SubscriptionInvoices => Set<SubscriptionInvoice>();
    public DbSet<TenantInvitation> TenantInvitations => Set<TenantInvitation>();
    public DbSet<TenantOffboardingRequest> TenantOffboardingRequests => Set<TenantOffboardingRequest>();
    public DbSet<DataExportJob> DataExportJobs => Set<DataExportJob>();
    public DbSet<TenantDomain> TenantDomains => Set<TenantDomain>();
    public DbSet<InstitutionHoliday> InstitutionHolidays => Set<InstitutionHoliday>();
    public DbSet<TenantTemplate> TenantTemplates => Set<TenantTemplate>();
    public DbSet<AdmissionNumberSequence> AdmissionNumberSequences => Set<AdmissionNumberSequence>();
    public DbSet<PlatformSupportTicket> PlatformSupportTickets => Set<PlatformSupportTicket>();
    public DbSet<PlatformSupportTicketMessage> PlatformSupportTicketMessages => Set<PlatformSupportTicketMessage>();
    public DbSet<PlatformSupportAccessGrant> PlatformSupportAccessGrants => Set<PlatformSupportAccessGrant>();
    public DbSet<PlatformNotice> PlatformNotices => Set<PlatformNotice>();
    public DbSet<SubscriptionInvoiceTransaction> SubscriptionInvoiceTransactions => Set<SubscriptionInvoiceTransaction>();
    public DbSet<PlatformFeatureFlag> PlatformFeatureFlags => Set<PlatformFeatureFlag>();
    public DbSet<PlatformPartner> PlatformPartners => Set<PlatformPartner>();
    public DbSet<PlatformTrialLead> PlatformTrialLeads => Set<PlatformTrialLead>();
    public DbSet<PlatformPartnerCommission> PlatformPartnerCommissions => Set<PlatformPartnerCommission>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FeatureCatalogItem>(b =>
        {
            b.ToTable("feature_catalog");
            b.HasKey(x => x.Key);
            b.Property(x => x.Key).HasMaxLength(100).IsRequired();
            b.Property(x => x.ModuleName).HasMaxLength(120).IsRequired();
            b.Property(x => x.DisplayName).HasMaxLength(160).IsRequired();
            b.Property(x => x.Category).HasMaxLength(64).IsRequired();
            b.Property(x => x.MeterUnit).HasMaxLength(64);
        });

        modelBuilder.Entity<SubscriptionPlan>(b =>
        {
            b.ToTable("subscription_plans");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(64).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500).IsRequired();
            b.Property(x => x.BillingInterval).HasMaxLength(32).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<PlanFeature>(b =>
        {
            b.ToTable("plan_features");
            b.HasKey(x => x.Id);
            b.Property(x => x.FeatureKey).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.PlanId, x.FeatureKey }).IsUnique();
            b.HasOne(x => x.Plan)
                .WithMany(x => x.Features)
                .HasForeignKey(x => x.PlanId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TenantFeatureOverride>(b =>
        {
            b.ToTable("tenant_feature_overrides");
            b.HasKey(x => new { x.TenantId, x.FeatureKey });
            b.Property(x => x.FeatureKey).HasMaxLength(100).IsRequired();
            b.Property(x => x.Source).HasMaxLength(48).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.ExpiresAtUtc });
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<FeatureCatalogItem>().WithMany().HasForeignKey(x => x.FeatureKey).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SubscriptionAddon>(b =>
        {
            b.ToTable("subscription_addons");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(64).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.FeatureKey).HasMaxLength(120).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<Tenant>(b =>
        {
            b.ToTable("tenants");
            b.HasKey(x => x.Id);
            b.Property(x => x.Slug).HasMaxLength(80).IsRequired();
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.InstitutionType).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.ContactEmail).HasMaxLength(256).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.DefaultTimezone).HasMaxLength(64).IsRequired();
            b.Property(x => x.DefaultCurrency).HasMaxLength(3).IsRequired();
            b.Property(x => x.Locale).HasMaxLength(16).IsRequired();
            b.HasIndex(x => x.Slug).IsUnique();
        });

        modelBuilder.Entity<TenantSettings>(b =>
        {
            b.ToTable("tenant_settings");
            b.HasKey(x => x.TenantId);
            b.Property(x => x.BrandingDisplayName).HasMaxLength(200).IsRequired();
            b.Property(x => x.SupportEmail).HasMaxLength(256);
            b.Property(x => x.SupportPhone).HasMaxLength(32);
            b.Property(x => x.DateFormat).HasMaxLength(32).IsRequired();
            b.Property(x => x.GstNumber).HasMaxLength(32);
            b.Property(x => x.PrimaryColorHex).HasMaxLength(16).IsRequired().HasDefaultValue("#0f172a");
            b.Property(x => x.LogoObjectKey).HasMaxLength(512);
            b.Property(x => x.AttendanceThresholdPercent).HasDefaultValue(75);
            b.Property(x => x.LateFeeGraceDays).HasDefaultValue(5);
            b.HasOne(x => x.Tenant)
                .WithOne(x => x.Settings)
                .HasForeignKey<TenantSettings>(x => x.TenantId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Branch>(b =>
        {
            b.ToTable("branches");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_branches_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.AddressLine).HasMaxLength(300);
            b.Property(x => x.City).HasMaxLength(100);
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.CountryCode).HasMaxLength(2).IsRequired();
            b.Property(x => x.TimezoneId).HasMaxLength(64).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(128).IsRequired();
            b.Property(x => x.UpdatedBy).HasMaxLength(128);
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            b.HasOne(x => x.Tenant)
                .WithMany(x => x.Branches)
                .HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TenantOnboardingStep>(b =>
        {
            b.ToTable("tenant_onboarding_steps");
            b.HasKey(x => x.Id);
            b.Property(x => x.StepKey).HasMaxLength(80).IsRequired();
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.StepKey }).IsUnique();
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TenantSubscription>(b =>
        {
            b.ToTable("tenant_subscriptions");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_tenant_subscriptions_tenant_id");
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.CancelReason).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.Status });
            b.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FeatureEntitlement>(b =>
        {
            b.ToTable("feature_entitlements");
            b.HasKey(x => x.Id);
            b.Property(x => x.FeatureKey).HasMaxLength(120).IsRequired();
            b.Property(x => x.Source).HasMaxLength(32).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.FeatureKey }).IsUnique();
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TenantUsage>(b =>
        {
            b.ToTable("tenant_usage");
            b.HasKey(x => x.Id);
            b.Property(x => x.MetricKey).HasMaxLength(80).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.MetricKey }).IsUnique();
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SubscriptionInvoice>(b =>
        {
            b.ToTable("subscription_invoices");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_subscription_invoices_tenant_id");
            b.Property(x => x.InvoiceNumber).HasMaxLength(64).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.HasIndex(x => x.InvoiceNumber).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.IssuedAtUtc });
            // Composite tenant-aware FK prevents cross-tenant subscription reference (SEC-TEN-003)
            b.HasOne<TenantSubscription>()
                .WithMany()
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.SubscriptionId })
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TenantInvitation>(b =>
        {
            b.ToTable("tenant_invitations");
            b.HasKey(x => x.Id);
            b.Property(x => x.Email).HasMaxLength(256).IsRequired();
            b.Property(x => x.RoleCode).HasMaxLength(64).IsRequired();
            b.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            b.HasIndex(x => x.TokenHash).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.Email });
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
            // Composite tenant-aware optional FK to branch (SEC-TEN-003)
            b.HasOne<Branch>()
                .WithMany()
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.BranchId })
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TenantOffboardingRequest>(b =>
        {
            b.ToTable("tenant_offboarding_requests");
            b.HasKey(x => x.Id);
            b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Status });
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DataExportJob>(b =>
        {
            b.ToTable("data_export_jobs");
            b.HasKey(x => x.Id);
            b.Property(x => x.ExportType).HasMaxLength(64).IsRequired();
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.Property(x => x.StorageObjectKey).HasMaxLength(512);
            b.Property(x => x.ErrorMessage).HasMaxLength(1000);
            b.HasIndex(x => new { x.TenantId, x.RequestedAtUtc });
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TenantDomain>(b =>
        {
            b.ToTable("tenant_domains");
            b.HasKey(x => x.Id);
            b.Property(x => x.Hostname).HasMaxLength(253).IsRequired();
            b.Property(x => x.VerificationTokenHash).HasMaxLength(128).IsRequired();
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.Property(x => x.VerificationError).HasMaxLength(300);
            b.HasIndex(x => x.Hostname).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.IsPrimary });
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InstitutionHoliday>(b =>
        {
            b.ToTable("institution_holidays");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.Category).HasMaxLength(32).IsRequired().HasDefaultValue("Public");
            b.Property(x => x.Description).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.Date });
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Branch>()
                .WithMany()
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.BranchId })
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TenantTemplate>(b =>
        {
            b.ToTable("tenant_templates");
            b.HasKey(x => x.Id);
            b.Property(x => x.TemplateKey).HasMaxLength(80).IsRequired();
            b.Property(x => x.Channel).HasMaxLength(32).IsRequired();
            b.Property(x => x.Locale).HasMaxLength(16).IsRequired();
            b.Property(x => x.Subject).HasMaxLength(200).IsRequired();
            b.Property(x => x.Body).HasMaxLength(8000).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.TemplateKey, x.Channel, x.Locale }).IsUnique();
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AdmissionNumberSequence>(b =>
        {
            b.ToTable("admission_number_sequences");
            b.HasKey(x => x.TenantId);
            b.Property(x => x.Prefix).HasMaxLength(24).IsRequired();
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlatformSupportTicket>(b =>
        {
            b.ToTable("platform_support_tickets");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_platform_support_tickets_tenant_id");
            b.Property(x => x.TicketNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.CreatedByEmail).HasMaxLength(256).IsRequired();
            b.Property(x => x.Subject).HasMaxLength(200).IsRequired();
            b.Property(x => x.Category).HasMaxLength(40).IsRequired();
            b.Property(x => x.Priority).HasMaxLength(24).IsRequired();
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.HasIndex(x => x.TicketNumber).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.Status, x.UpdatedAtUtc });
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlatformSupportTicketMessage>(b =>
        {
            b.ToTable("platform_support_ticket_messages");
            b.HasKey(x => x.Id);
            b.Property(x => x.AuthorType).HasMaxLength(24).IsRequired();
            b.Property(x => x.AuthorDisplayName).HasMaxLength(160).IsRequired();
            b.Property(x => x.Body).HasMaxLength(4000).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.TicketId, x.CreatedAtUtc });
            b.HasOne(x => x.Ticket)
                .WithMany(x => x.Messages)
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.TicketId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlatformSupportAccessGrant>(b =>
        {
            b.ToTable("platform_support_access_grants");
            b.HasKey(x => x.Id);
            b.Property(x => x.RequestedByEmail).HasMaxLength(256).IsRequired();
            b.Property(x => x.Scope).HasMaxLength(48).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.Property(x => x.DecisionReason).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.Status, x.ExpiresAtUtc });
            b.HasIndex(x => new { x.TenantId, x.TicketId });
            b.HasOne(x => x.Ticket)
                .WithMany(x => x.AccessGrants)
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.TicketId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlatformNotice>(b =>
        {
            b.ToTable("platform_notices");
            b.HasKey(x => x.Id);
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.Body).HasMaxLength(2000).IsRequired();
            b.Property(x => x.Severity).HasMaxLength(24).IsRequired();
            b.HasIndex(x => new { x.IsPublished, x.StartsAtUtc, x.EndsAtUtc });
        });

        modelBuilder.Entity<SubscriptionInvoiceTransaction>(b =>
        {
            b.ToTable("subscription_invoice_transactions");
            b.HasKey(x => x.Id);
            b.Property(x => x.TransactionType).HasMaxLength(24).IsRequired();
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.Property(x => x.PaymentReference).HasMaxLength(160);
            b.Property(x => x.Notes).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.InvoiceId, x.CreatedAtUtc });
            b.HasIndex(x => new { x.Status, x.TransactionType });
            b.HasIndex(x => x.RelatedTransactionId);
            b.HasOne(x => x.Invoice)
                .WithMany()
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.InvoiceId })
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlatformFeatureFlag>(b =>
        {
            b.ToTable("platform_feature_flags");
            b.HasKey(x => x.Key);
            b.Property(x => x.Key).HasMaxLength(100).IsRequired();
            b.Property(x => x.DisplayName).HasMaxLength(160).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500).IsRequired();
            b.Property(x => x.Environment).HasMaxLength(32).IsRequired();
        });

        modelBuilder.Entity<PlatformPartner>(b =>
        {
            b.ToTable("platform_partners");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.PartnerType).HasMaxLength(32).IsRequired();
            b.Property(x => x.ContactName).HasMaxLength(120).IsRequired();
            b.Property(x => x.ContactEmail).HasMaxLength(256).IsRequired();
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasIndex(x => x.Status);
        });

        modelBuilder.Entity<PlatformTrialLead>(b =>
        {
            b.ToTable("platform_trial_leads");
            b.HasKey(x => x.Id);
            b.Property(x => x.InstitutionName).HasMaxLength(200).IsRequired();
            b.Property(x => x.ContactName).HasMaxLength(120).IsRequired();
            b.Property(x => x.ContactEmail).HasMaxLength(256).IsRequired();
            b.Property(x => x.Phone).HasMaxLength(32);
            b.Property(x => x.DesiredPlanCode).HasMaxLength(64).IsRequired();
            b.Property(x => x.Stage).HasMaxLength(32).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.HasIndex(x => new { x.AssignedSalesUserId, x.Stage });
            b.HasIndex(x => x.PartnerId);
            b.HasOne<PlatformPartner>().WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<PlatformPartnerCommission>(b =>
        {
            b.ToTable("platform_partner_commissions");
            b.HasKey(x => x.Id);
            b.Property(x => x.EntryType).HasMaxLength(24).IsRequired();
            b.Property(x => x.PeriodLabel).HasMaxLength(32).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.Property(x => x.Reference).HasMaxLength(160);
            b.HasIndex(x => new { x.PartnerId, x.PeriodLabel });
            b.HasOne<PlatformPartner>().WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.Restrict);
        });

        base.OnModelCreating(modelBuilder);
    }
}
