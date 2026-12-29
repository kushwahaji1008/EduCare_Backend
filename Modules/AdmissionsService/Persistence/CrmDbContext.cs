using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.Modules.Crm.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Modules.Crm.Persistence;

public sealed class CrmDbContext(
    DbContextOptions<CrmDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCoreDbContextBase(options, clock, currentActor)
{
    public DbSet<LeadSource> LeadSources => Set<LeadSource>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<FollowUp> FollowUps => Set<FollowUp>();
    public DbSet<DemoSession> DemoSessions => Set<DemoSession>();
    public DbSet<AdmissionChecklistTemplate> AdmissionChecklistTemplates => Set<AdmissionChecklistTemplate>();
    public DbSet<AdmissionApplication> Admissions => Set<AdmissionApplication>();
    public DbSet<AdmissionDocument> AdmissionDocuments => Set<AdmissionDocument>();
    public DbSet<AdmissionReview> AdmissionReviews => Set<AdmissionReview>();
    public DbSet<FileScanResult> FileScanResults => Set<FileScanResult>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LeadSource>(b =>
        {
            b.ToTable("lead_sources");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_lead_sources_tenant_id");
            b.Property(x => x.Code).HasMaxLength(64).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<Lead>(b =>
        {
            b.ToTable("leads");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_leads_tenant_id");
            b.Property(x => x.InquiryNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.StudentName).HasMaxLength(160).IsRequired();
            b.Property(x => x.GuardianName).HasMaxLength(160);
            b.Property(x => x.Phone).HasMaxLength(32).IsRequired();
            b.Property(x => x.Email).HasMaxLength(256);
            b.Property(x => x.TargetProgram).HasMaxLength(160);
            b.Property(x => x.CaptureChannel).HasMaxLength(32).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16).IsRequired();
            b.Property(x => x.LostReason).HasMaxLength(200);
            b.Property(x => x.Notes).HasMaxLength(2000);
            b.HasIndex(x => new { x.TenantId, x.InquiryNumber }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.Status, x.NextFollowUpAtUtc });
            b.HasOne(x => x.Source)
                .WithMany()
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.SourceId })
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FollowUp>(b =>
        {
            b.ToTable("follow_ups");
            b.HasKey(x => x.Id);
            b.Property(x => x.Channel).HasMaxLength(32).IsRequired();
            b.Property(x => x.Summary).HasMaxLength(1500).IsRequired();
            b.Property(x => x.Outcome).HasMaxLength(200);
            b.HasIndex(x => new { x.TenantId, x.LeadId, x.OccurredAtUtc });
            b.HasOne(x => x.Lead)
                .WithMany(x => x.FollowUps)
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.LeadId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DemoSession>(b =>
        {
            b.ToTable("demo_sessions");
            b.HasKey(x => x.Id);
            b.Property(x => x.Topic).HasMaxLength(200).IsRequired();
            b.Property(x => x.FacultyName).HasMaxLength(160);
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.Property(x => x.Feedback).HasMaxLength(1000);
            b.HasIndex(x => new { x.TenantId, x.ScheduledAtUtc });
            b.HasOne(x => x.Lead)
                .WithMany(x => x.DemoSessions)
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.LeadId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AdmissionChecklistTemplate>(b =>
        {
            b.ToTable("admission_checklist_templates");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentType).HasMaxLength(64).IsRequired();
            b.Property(x => x.DisplayName).HasMaxLength(160).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.DocumentType }).IsUnique();
        });

        modelBuilder.Entity<AdmissionApplication>(b =>
        {
            b.ToTable("admissions");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_admissions_tenant_id");
            b.Property(x => x.ApplicationNumber).HasMaxLength(40).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.ApplicantFirstName).HasMaxLength(100).IsRequired();
            b.Property(x => x.ApplicantLastName).HasMaxLength(100).IsRequired();
            b.Property(x => x.Gender).HasMaxLength(24);
            b.Property(x => x.ApplicantEmail).HasMaxLength(256);
            b.Property(x => x.ApplicantPhone).HasMaxLength(32);
            b.Property(x => x.AcademicSessionName).HasMaxLength(64).IsRequired();
            b.Property(x => x.TargetClassName).HasMaxLength(80);
            b.Property(x => x.TargetSectionName).HasMaxLength(40);
            b.Property(x => x.TargetCourseName).HasMaxLength(120);
            b.Property(x => x.TargetBatchName).HasMaxLength(80);
            b.Property(x => x.PrimaryGuardianName).HasMaxLength(160).IsRequired();
            b.Property(x => x.PrimaryGuardianRelationship).HasMaxLength(32).IsRequired();
            b.Property(x => x.PrimaryGuardianPhone).HasMaxLength(32).IsRequired();
            b.Property(x => x.PrimaryGuardianEmail).HasMaxLength(256);
            b.Property(x => x.AssignedAdmissionNumber).HasMaxLength(64);
            b.Property(x => x.DecisionRemarks).HasMaxLength(1000);
            b.HasIndex(x => new { x.TenantId, x.ApplicationNumber }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.Status });
            b.HasOne<Lead>()
                .WithMany()
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.LeadId })
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AdmissionDocument>(b =>
        {
            b.ToTable("admission_documents");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentType).HasMaxLength(64).IsRequired();
            b.Property(x => x.OriginalFileName).HasMaxLength(160).IsRequired();
            b.Property(x => x.StorageObjectKey).HasMaxLength(512).IsRequired();
            b.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            b.Property(x => x.Sha256Checksum).HasMaxLength(64).IsRequired();
            b.Property(x => x.ScanStatus).HasMaxLength(32).IsRequired();
            b.Property(x => x.VerificationStatus).HasMaxLength(32).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AdmissionId });
            b.HasOne(x => x.Admission)
                .WithMany(x => x.Documents)
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.AdmissionId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AdmissionReview>(b =>
        {
            b.ToTable("admission_reviews");
            b.HasKey(x => x.Id);
            b.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.Remarks).HasMaxLength(1000);
            b.HasIndex(x => new { x.TenantId, x.AdmissionId, x.ReviewedAtUtc });
            b.HasOne(x => x.Admission)
                .WithMany(x => x.Reviews)
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.AdmissionId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FileScanResult>(b =>
        {
            b.ToTable("file_scan_results");
            b.HasKey(x => x.Id);
            b.Property(x => x.StorageObjectKey).HasMaxLength(512).IsRequired();
            b.Property(x => x.EngineName).HasMaxLength(64).IsRequired();
            b.Property(x => x.Verdict).HasMaxLength(32).IsRequired();
            b.Property(x => x.SignatureName).HasMaxLength(256);
            b.HasIndex(x => new { x.TenantId, x.StorageObjectKey });
        });

        base.OnModelCreating(modelBuilder);
    }
}
