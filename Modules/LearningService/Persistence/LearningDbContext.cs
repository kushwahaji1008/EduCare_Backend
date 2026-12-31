using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Learning.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Learning.Persistence;

public sealed class LearningDbContext(
    DbContextOptions<LearningDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCareDbContextBase(options, clock, currentActor)
{
    public DbSet<LmsCourse> LmsCourses => Set<LmsCourse>();
    public DbSet<LmsModule> LmsModules => Set<LmsModule>();
    public DbSet<LmsLesson> LmsLessons => Set<LmsLesson>();
    public DbSet<LessonCompletion> LessonCompletions => Set<LessonCompletion>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<AssignmentSubmission> AssignmentSubmissions => Set<AssignmentSubmission>();
    public DbSet<DoubtTicket> DoubtTickets => Set<DoubtTicket>();
    public DbSet<DoubtMessage> DoubtMessages => Set<DoubtMessage>();
    public DbSet<CoachingBatchProfile> CoachingBatchProfiles => Set<CoachingBatchProfile>();
    public DbSet<TrialClassBooking> TrialClassBookings => Set<TrialClassBooking>();
    public DbSet<BatchTransferRecord> BatchTransferRecords => Set<BatchTransferRecord>();
    public DbSet<SchoolHouse> SchoolHouses => Set<SchoolHouse>();
    public DbSet<SchoolActivity> SchoolActivities => Set<SchoolActivity>();
    public DbSet<SchoolDiaryEntry> SchoolDiaryEntries => Set<SchoolDiaryEntry>();
    public DbSet<PtmBooking> PtmBookings => Set<PtmBooking>();
    public DbSet<StudentCertificate> StudentCertificates => Set<StudentCertificate>();
    public DbSet<StudentPromotionRecord> StudentPromotionRecords => Set<StudentPromotionRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LmsCourse>(b =>
        {
            b.ToTable("lms_courses");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_lms_courses_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.Description).HasMaxLength(2000);
            b.Property(x => x.TargetProgram).HasMaxLength(120);
            b.Property(x => x.ScopeType).HasMaxLength(24);
            b.Property(x => x.CoverImageObjectKey).HasMaxLength(500);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.Status, x.IsPublished });
        });

        modelBuilder.Entity<LmsModule>(b =>
        {
            b.ToTable("lms_modules");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_lms_modules_tenant_id");
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasOne<LmsCourse>().WithMany(x => x.Modules).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.LmsCourseId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LmsLesson>(b =>
        {
            b.ToTable("lms_lessons");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_lms_lessons_tenant_id");
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.ContentType).HasMaxLength(24).IsRequired();
            b.Property(x => x.ContentBody).HasMaxLength(8000);
            b.Property(x => x.ApprovedVideoUrl).HasMaxLength(1000);
            b.Property(x => x.MaterialObjectKey).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasOne<LmsModule>().WithMany(x => x.Lessons).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.LmsModuleId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LessonCompletion>(b =>
        {
            b.ToTable("lesson_completions");
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.TenantId, x.LmsLessonId, x.StudentId }).IsUnique();
            b.HasOne<LmsLesson>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.LmsLessonId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Assignment>(b =>
        {
            b.ToTable("assignments");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_assignments_tenant_id");
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.Instructions).HasMaxLength(4000).IsRequired();
            b.Property(x => x.ScopeType).HasMaxLength(24);
            b.Property(x => x.AttachmentObjectKey).HasMaxLength(500);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.DueAtUtc });
            b.HasIndex(x => new { x.TenantId, x.Status });
        });

        modelBuilder.Entity<AssignmentSubmission>(b =>
        {
            b.ToTable("assignment_submissions");
            b.HasKey(x => x.Id);
            b.Property(x => x.TextResponse).HasMaxLength(8000);
            b.Property(x => x.AttachmentObjectKey).HasMaxLength(500);
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.Property(x => x.PreviousSubmissionJson).HasColumnType("jsonb");
            b.Property(x => x.Feedback).HasMaxLength(2000);
            b.HasIndex(x => new { x.TenantId, x.AssignmentId, x.StudentId }).IsUnique();
            b.HasOne<Assignment>().WithMany(x => x.Submissions).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.AssignmentId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DoubtTicket>(b =>
        {
            b.ToTable("doubt_tickets");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_doubt_tickets_tenant_id");
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.SubjectTopic).HasMaxLength(160).IsRequired();
            b.Property(x => x.QuestionText).HasMaxLength(4000).IsRequired();
            b.Property(x => x.MentorAnswer).HasMaxLength(4000);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
        });

        modelBuilder.Entity<DoubtMessage>(b =>
        {
            b.ToTable("doubt_messages");
            b.HasKey(x => x.Id);
            b.Property(x => x.SenderRole).HasMaxLength(40).IsRequired();
            b.Property(x => x.MessageText).HasMaxLength(4000).IsRequired();
            b.Property(x => x.AttachmentObjectKey).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.DoubtTicketId, x.CreatedAtUtc });
            b.HasOne<DoubtTicket>().WithMany(x => x.Messages).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.DoubtTicketId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CoachingBatchProfile>(b => { b.ToTable("coaching_batch_profiles"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_coaching_batch_profiles_tenant_id"); b.Property(x => x.BatchCode).HasMaxLength(40).IsRequired(); b.Property(x => x.BatchName).HasMaxLength(160).IsRequired(); b.HasIndex(x => new { x.TenantId, x.BatchCode }).IsUnique(); });
        modelBuilder.Entity<TrialClassBooking>(b => { b.ToTable("trial_class_bookings"); b.HasKey(x => x.Id); b.Property(x => x.ProspectName).HasMaxLength(160).IsRequired(); b.Property(x => x.Status).HasMaxLength(24).IsRequired(); b.HasOne<CoachingBatchProfile>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.CoachingBatchProfileId }).OnDelete(DeleteBehavior.Restrict); });
        modelBuilder.Entity<BatchTransferRecord>(b => { b.ToTable("batch_transfer_records"); b.HasKey(x => x.Id); b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.HasOne<CoachingBatchProfile>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.FromBatchProfileId }).OnDelete(DeleteBehavior.Restrict); b.HasOne<CoachingBatchProfile>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.ToBatchProfileId }).OnDelete(DeleteBehavior.Restrict); });
        modelBuilder.Entity<SchoolHouse>(b => { b.ToTable("school_houses"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_school_houses_tenant_id"); b.Property(x => x.Name).HasMaxLength(80).IsRequired(); b.Property(x => x.ColorHex).HasMaxLength(16).IsRequired(); b.HasIndex(x => new { x.TenantId, x.Name }).IsUnique(); });
        modelBuilder.Entity<SchoolActivity>(b => { b.ToTable("school_activities"); b.HasKey(x => x.Id); b.Property(x => x.Title).HasMaxLength(160).IsRequired(); b.Property(x => x.Category).HasMaxLength(32).IsRequired(); });
        modelBuilder.Entity<SchoolDiaryEntry>(b => { b.ToTable("school_diary_entries"); b.HasKey(x => x.Id); b.Property(x => x.TargetClassSection).HasMaxLength(80).IsRequired(); b.Property(x => x.Summary).HasMaxLength(2000).IsRequired(); b.HasIndex(x => new { x.TenantId, x.EntryDate }); });
        modelBuilder.Entity<PtmBooking>(b => { b.ToTable("ptm_bookings"); b.HasKey(x => x.Id); b.Property(x => x.Status).HasMaxLength(24).IsRequired(); b.Property(x => x.Notes).HasMaxLength(1000); b.HasIndex(x => new { x.TenantId, x.TeacherUserId, x.SlotStartUtc }).IsUnique(); });
        modelBuilder.Entity<StudentCertificate>(b => { b.ToTable("student_certificates"); b.HasKey(x => x.Id); b.Property(x => x.CertificateType).HasMaxLength(32).IsRequired(); b.Property(x => x.CertificateNumber).HasMaxLength(64).IsRequired(); b.HasIndex(x => new { x.TenantId, x.CertificateNumber }).IsUnique(); });
        modelBuilder.Entity<StudentPromotionRecord>(b => { b.ToTable("student_promotion_records"); b.HasKey(x => x.Id); b.Property(x => x.FromSessionClass).HasMaxLength(120).IsRequired(); b.Property(x => x.ToSessionClass).HasMaxLength(120).IsRequired(); b.Property(x => x.Outcome).HasMaxLength(24).IsRequired(); b.HasIndex(x => new { x.TenantId, x.StudentId, x.DecidedAtUtc }); });
        base.OnModelCreating(modelBuilder);
    }
}
