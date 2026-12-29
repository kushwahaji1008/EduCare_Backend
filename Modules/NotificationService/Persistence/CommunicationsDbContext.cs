using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.Modules.Communications.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Modules.Communications.Persistence;

public sealed class CommunicationsDbContext(
    DbContextOptions<CommunicationsDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCoreDbContextBase(options, clock, currentActor)
{
    public DbSet<NotificationTemplate> NotificationTemplates => Set<NotificationTemplate>();
    public DbSet<Notice> Notices => Set<Notice>();
    public DbSet<InAppNotification> InAppNotifications => Set<InAppNotification>();
    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<SafeguardedMessage> SafeguardedMessages => Set<SafeguardedMessage>();
    public DbSet<PushDeviceToken> PushDeviceTokens => Set<PushDeviceToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NotificationTemplate>(b =>
        {
            b.ToTable("notification_templates"); b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(64).IsRequired();
            b.Property(x => x.Channel).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.Property(x => x.Locale).HasMaxLength(16).IsRequired();
            b.Property(x => x.SubjectTemplate).HasMaxLength(300);
            b.Property(x => x.BodyTemplate).HasMaxLength(4000).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code, x.Channel, x.Locale }).IsUnique();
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

        modelBuilder.Entity<InAppNotification>(b =>
        {
            b.ToTable("in_app_notifications"); b.HasKey(x => x.Id);
            b.Property(x => x.Category).HasMaxLength(40).IsRequired();
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.Body).HasMaxLength(2000).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.RecipientUserId, x.IsRead, x.CreatedAtUtc });
        });

        modelBuilder.Entity<NotificationDelivery>(b =>
        {
            b.ToTable("notification_deliveries"); b.HasKey(x => x.Id);
            b.Property(x => x.Channel).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.Property(x => x.Category).HasMaxLength(40).IsRequired();
            b.Property(x => x.RecipientAddress).HasMaxLength(256).IsRequired();
            b.Property(x => x.TemplateCode).HasMaxLength(64);
            b.Property(x => x.Locale).HasMaxLength(16).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.ProviderName).HasMaxLength(40);
            b.Property(x => x.ProviderReference).HasMaxLength(160);
            b.Property(x => x.LastError).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
        });

        modelBuilder.Entity<NotificationPreference>(b =>
        {
            b.ToTable("notification_preferences"); b.HasKey(x => x.Id);
            b.Property(x => x.Channel).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.Property(x => x.Category).HasMaxLength(40).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.UserId, x.Channel, x.Category }).IsUnique();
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

        base.OnModelCreating(modelBuilder);
    }
}
