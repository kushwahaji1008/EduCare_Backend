using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Communications.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Communications.Persistence;

public sealed class CommunicationsDbContext(
    DbContextOptions<CommunicationsDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCareDbContextBase(options, clock, currentActor)
{
    public DbSet<NotificationTemplate> NotificationTemplates => Set<NotificationTemplate>();
    public DbSet<NotificationTemplateVersion> NotificationTemplateVersions => Set<NotificationTemplateVersion>();
    public DbSet<Notice> Notices => Set<Notice>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<InAppNotification> InAppNotifications => Set<InAppNotification>();
    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<UserNotificationPreference> UserNotificationPreferences => Set<UserNotificationPreference>();
    public DbSet<SafeguardedMessage> SafeguardedMessages => Set<SafeguardedMessage>();
    public DbSet<PushDeviceToken> PushDeviceTokens => Set<PushDeviceToken>();
    public DbSet<TenantMessageUsage> TenantMessageUsages => Set<TenantMessageUsage>();
    public DbSet<NotificationCreditTransaction> NotificationCreditTransactions => Set<NotificationCreditTransaction>();
    public DbSet<NotificationDispatchJob> NotificationDispatchJobs => Set<NotificationDispatchJob>();
    public DbSet<NotificationIdempotencyRecord> NotificationIdempotencyRecords => Set<NotificationIdempotencyRecord>();
    public DbSet<NotificationProviderWebhookLog> NotificationProviderWebhookLogs => Set<NotificationProviderWebhookLog>();
    public DbSet<NotificationDeadLetter> NotificationDeadLetters => Set<NotificationDeadLetter>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NotificationTemplate>(b =>
        {
            b.ToTable("notification_templates"); b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(64).IsRequired();
            b.Property(x => x.EventKey).HasMaxLength(80).IsRequired();
            b.Property(x => x.Channel).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.Property(x => x.Locale).HasMaxLength(16).IsRequired();
            b.Property(x => x.SubjectTemplate).HasMaxLength(300);
            b.Property(x => x.BodyTemplate).HasMaxLength(4000).IsRequired();
            b.Property(x => x.ProviderTemplateId).HasMaxLength(100);
            b.HasIndex(x => new { x.TenantId, x.Code, x.Channel, x.Locale }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.EventKey, x.Channel, x.Locale });
        });

        modelBuilder.Entity<NotificationTemplateVersion>(b =>
        {
            b.ToTable("notification_template_versions"); b.HasKey(x => x.Id);
            b.Property(x => x.SubjectTemplate).HasMaxLength(300);
            b.Property(x => x.BodyTemplate).HasMaxLength(4000).IsRequired();
            b.Property(x => x.ProviderTemplateId).HasMaxLength(100);
            b.HasIndex(x => new { x.TenantId, x.TemplateId, x.Version }).IsUnique();
        });

        modelBuilder.Entity<Notice>(b =>
        {
            b.ToTable("notices"); b.HasKey(x => x.Id);
            b.Property(x => x.AudienceScope).HasMaxLength(24).IsRequired();
            b.Property(x => x.Category).HasMaxLength(40).IsRequired();
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.Body).HasMaxLength(4000).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.PublishedAtUtc });
        });

        modelBuilder.Entity<Announcement>(b =>
        {
            b.ToTable("announcements"); b.HasKey(x => x.Id);
            b.Property(x => x.TargetScopeType).HasMaxLength(30).IsRequired();
            b.Property(x => x.TargetScopeIdsJson).HasColumnType("jsonb");
            b.Property(x => x.ChannelsJson).HasColumnType("jsonb").IsRequired();
            b.Property(x => x.Category).HasMaxLength(40).IsRequired();
            b.Property(x => x.Priority).HasMaxLength(20).IsRequired();
            b.Property(x => x.Title).HasMaxLength(160).IsRequired();
            b.Property(x => x.Body).HasMaxLength(8000).IsRequired();
            b.Property(x => x.Status).HasMaxLength(20).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Status, x.ScheduledAtUtc });
        });

        modelBuilder.Entity<InAppNotification>(b =>
        {
            b.ToTable("in_app_notifications"); b.HasKey(x => x.Id);
            b.Property(x => x.Category).HasMaxLength(40).IsRequired();
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.Body).HasMaxLength(2000).IsRequired();
            b.Property(x => x.ActionUrl).HasMaxLength(300);
            b.Property(x => x.Priority).HasMaxLength(20).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.RecipientUserId, x.IsRead, x.CreatedAtUtc });
        });

        modelBuilder.Entity<NotificationDelivery>(b =>
        {
            b.ToTable("notification_deliveries"); b.HasKey(x => x.Id);
            b.Property(x => x.Channel).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.Property(x => x.Category).HasMaxLength(40).IsRequired();
            b.Property(x => x.RecipientAddress).HasMaxLength(256).IsRequired();
            b.Property(x => x.DestinationMasked).HasMaxLength(120).IsRequired();
            b.Property(x => x.TemplateCode).HasMaxLength(64);
            b.Property(x => x.Locale).HasMaxLength(16).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.ProviderName).HasMaxLength(40);
            b.Property(x => x.ProviderReference).HasMaxLength(160);
            b.Property(x => x.LastError).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
            b.HasIndex(x => new { x.TenantId, x.ProviderReference });
        });

        modelBuilder.Entity<NotificationPreference>(b =>
        {
            b.ToTable("notification_preferences"); b.HasKey(x => x.Id);
            b.Property(x => x.Channel).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.Property(x => x.Category).HasMaxLength(40).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.UserId, x.Channel, x.Category }).IsUnique();
        });

        modelBuilder.Entity<UserNotificationPreference>(b =>
        {
            b.ToTable("user_notification_preferences");
            b.HasKey(x => new { x.TenantId, x.UserId, x.Category });
            b.Property(x => x.Category).HasMaxLength(40).IsRequired();
        });

        modelBuilder.Entity<SafeguardedMessage>(b =>
        {
            b.ToTable("safeguarded_messages"); b.HasKey(x => x.Id);
            b.Property(x => x.SenderRole).HasMaxLength(40).IsRequired();
            b.Property(x => x.Subject).HasMaxLength(200).IsRequired();
            b.Property(x => x.Body).HasMaxLength(4000).IsRequired();
            b.Property(x => x.FlagReason).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.RecipientUserId, x.SentAtUtc });
        });

        modelBuilder.Entity<PushDeviceToken>(b =>
        {
            b.ToTable("push_device_tokens"); b.HasKey(x => x.Id);
            b.Property(x => x.Platform).HasMaxLength(16).IsRequired();
            b.Property(x => x.DeviceToken).HasMaxLength(512).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.UserId, x.DeviceToken }).IsUnique();
        });

        modelBuilder.Entity<TenantMessageUsage>(b =>
        {
            b.ToTable("tenant_message_usage", t => t.HasCheckConstraint("ck_tenant_message_usage_non_negative", "credit_balance >= 0"));
            b.HasKey(x => x.TenantId);
        });

        modelBuilder.Entity<NotificationCreditTransaction>(b =>
        {
            b.ToTable("notification_credit_transactions"); b.HasKey(x => x.Id);
            b.Property(x => x.TxType).HasMaxLength(24).IsRequired();
            b.Property(x => x.Channel).HasMaxLength(20);
            b.Property(x => x.ReferenceId).HasMaxLength(160).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(300).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.ReferenceId, x.TxType }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<NotificationDispatchJob>(b =>
        {
            b.ToTable("notification_dispatch_jobs"); b.HasKey(x => x.Id);
            b.Property(x => x.IdempotencyKey).HasMaxLength(200).IsRequired();
            b.Property(x => x.EventKey).HasMaxLength(80).IsRequired();
            b.Property(x => x.Category).HasMaxLength(40).IsRequired();
            b.Property(x => x.Channel).HasMaxLength(20).IsRequired();
            b.Property(x => x.DestinationAddress).HasMaxLength(256).IsRequired();
            b.Property(x => x.DestinationMasked).HasMaxLength(120).IsRequired();
            b.Property(x => x.Subject).HasMaxLength(200).IsRequired();
            b.Property(x => x.Body).HasMaxLength(8000).IsRequired();
            b.Property(x => x.Locale).HasMaxLength(16).IsRequired();
            b.Property(x => x.ProviderTemplateId).HasMaxLength(100);
            b.Property(x => x.TemplateParametersJson).HasColumnType("jsonb");
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.Property(x => x.LastError).HasMaxLength(500);
            b.Property(x => x.CreditReferenceId).HasMaxLength(160);
            b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.Status, x.NextAttemptAtUtc });
        });

        modelBuilder.Entity<NotificationIdempotencyRecord>(b =>
        {
            b.ToTable("notification_idempotency_records"); b.HasKey(x => x.Id);
            b.Property(x => x.IdempotencyKey).HasMaxLength(200).IsRequired();
            b.Property(x => x.EventKey).HasMaxLength(80).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        });

        modelBuilder.Entity<NotificationProviderWebhookLog>(b =>
        {
            b.ToTable("notification_provider_webhook_logs"); b.HasKey(x => x.Id);
            b.Property(x => x.ProviderName).HasMaxLength(40).IsRequired();
            b.Property(x => x.ProviderEventId).HasMaxLength(160).IsRequired();
            b.Property(x => x.ProviderMessageId).HasMaxLength(160);
            b.Property(x => x.StatusReported).HasMaxLength(40).IsRequired();
            b.Property(x => x.PayloadSha256).HasMaxLength(64).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.ProviderName, x.ProviderEventId }).IsUnique();
        });

        modelBuilder.Entity<NotificationDeadLetter>(b =>
        {
            b.ToTable("notification_dead_letters"); b.HasKey(x => x.Id);
            b.Property(x => x.EventKey).HasMaxLength(80).IsRequired();
            b.Property(x => x.Channel).HasMaxLength(20).IsRequired();
            b.Property(x => x.DestinationMasked).HasMaxLength(120).IsRequired();
            b.Property(x => x.ErrorSummary).HasMaxLength(1000).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.ResolvedAtUtc, x.CreatedAtUtc });
        });

        base.OnModelCreating(modelBuilder);
    }
}
