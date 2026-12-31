using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Exam.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Exam.Persistence;

public sealed class ExamDbContext(
    DbContextOptions<ExamDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCareDbContextBase(options, clock, currentActor)
{
    public DbSet<GradingScale> GradingScales => Set<GradingScale>();
    public DbSet<GradeBand> GradeBands => Set<GradeBand>();
    public DbSet<TestSeries> TestSeries => Set<TestSeries>();
    public DbSet<EduCare.Modules.Exam.Domain.Exam> Exams => Set<EduCare.Modules.Exam.Domain.Exam>();
    public DbSet<ExamSubject> ExamSubjects => Set<ExamSubject>();
    public DbSet<ExamRosterEntry> ExamRosterEntries => Set<ExamRosterEntry>();
    public DbSet<ExamMark> ExamMarks => Set<ExamMark>();
    public DbSet<ExamResultSummary> ExamResultSummaries => Set<ExamResultSummary>();
    public DbSet<OmrImportBatch> OmrImportBatches => Set<OmrImportBatch>();
    public DbSet<ResultReevaluationRequest> ResultReevaluationRequests => Set<ResultReevaluationRequest>();
    public DbSet<QuestionBankItem> QuestionBankItems => Set<QuestionBankItem>();
    public DbSet<TestBlueprint> TestBlueprints => Set<TestBlueprint>();
    public DbSet<OnlineTestAttempt> OnlineTestAttempts => Set<OnlineTestAttempt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GradingScale>(b =>
        {
            b.ToTable("grading_scales");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_grading_scales_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            b.HasIndex(x => x.TenantId)
                .HasDatabaseName("ix_grading_scales_one_default_per_tenant")
                .HasFilter("is_default = true")
                .IsUnique();
        });

        modelBuilder.Entity<GradeBand>(b =>
        {
            b.ToTable("grade_bands");
            b.HasKey(x => x.Id);
            b.Property(x => x.GradeLetter).HasMaxLength(12).IsRequired();
            b.HasOne<GradingScale>().WithMany(x => x.Bands).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.GradingScaleId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TestSeries>(b =>
        {
            b.ToTable("test_series");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_test_series_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<EduCare.Modules.Exam.Domain.Exam>(b =>
        {
            b.ToTable("exams");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_exams_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.ExamType).HasMaxLength(32).IsRequired();
            b.Property(x => x.Mode).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.ScopeType).HasMaxLength(24);
            b.Property(x => x.AcademicSessionName).HasMaxLength(64).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.Status });
        });

        modelBuilder.Entity<ExamSubject>(b =>
        {
            b.ToTable("exam_subjects", t =>
            {
                t.HasCheckConstraint("ck_exam_subjects_marks_bounds", "max_marks > 0 AND pass_marks >= 0 AND pass_marks <= max_marks");
            });
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_exam_subjects_tenant_id");
            b.Property(x => x.SubjectName).HasMaxLength(120).IsRequired();
            b.Property(x => x.AnswerKeyJson).HasColumnType("jsonb");
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.ExamId, x.SubjectId }).IsUnique();
            b.HasOne<EduCare.Modules.Exam.Domain.Exam>().WithMany(x => x.Subjects).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.ExamId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamRosterEntry>(b =>
        {
            b.ToTable("exam_roster_entries");
            b.HasKey(x => x.Id);
            b.Property(x => x.RollNumber).HasMaxLength(40).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.ExamId, x.StudentId }).IsUnique();
            b.HasOne<EduCare.Modules.Exam.Domain.Exam>().WithMany(x => x.Roster).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.ExamId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExamMark>(b =>
        {
            b.ToTable("exam_marks");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_exam_marks_tenant_id");
            b.Property(x => x.Source).HasMaxLength(24).IsRequired();
            b.Property(x => x.Remarks).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.ExamSubjectId, x.StudentId }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.ExamId, x.StudentId });
            b.HasOne<ExamSubject>().WithMany(x => x.Marks).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.ExamSubjectId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamResultSummary>(b =>
        {
            b.ToTable("exam_results_summary");
            b.HasKey(x => x.Id);
            b.Property(x => x.OverallGrade).HasMaxLength(16).IsRequired();
            b.Property(x => x.ReportCardObjectKey).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.ExamId, x.StudentId }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.ExamId, x.Rank });
            b.HasOne<EduCare.Modules.Exam.Domain.Exam>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.ExamId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OmrImportBatch>(b =>
        {
            b.ToTable("omr_import_batches");
            b.HasKey(x => x.Id);
            b.Property(x => x.SourceObjectKey).HasMaxLength(500);
            b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.ErrorSummaryJson).HasColumnType("jsonb");
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.ExamId, x.CreatedAtUtc });
            b.HasOne<EduCare.Modules.Exam.Domain.Exam>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.ExamId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ResultReevaluationRequest>(b =>
        {
            b.ToTable("result_reevaluation_requests");
            b.HasKey(x => x.Id);
            b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            b.Property(x => x.DecisionNotes).HasMaxLength(1000);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.ExamId, x.Status });
            b.HasOne<ExamMark>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.ExamMarkId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<QuestionBankItem>(b =>
        {
            b.ToTable("question_bank_items");
            b.HasKey(x => x.Id);
            b.Property(x => x.SubjectCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.Topic).HasMaxLength(120).IsRequired();
            b.Property(x => x.TagsCsv).HasMaxLength(300).IsRequired();
            b.Property(x => x.Difficulty).HasConversion<string>().HasMaxLength(16).IsRequired();
            b.Property(x => x.QuestionType).HasMaxLength(24).IsRequired();
            b.Property(x => x.Prompt).HasMaxLength(4000).IsRequired();
            b.Property(x => x.OptionsJson).HasColumnType("jsonb");
            b.Property(x => x.CorrectAnswerJson).HasColumnType("jsonb");
            b.Property(x => x.CorrectAnswerHash).HasMaxLength(128).IsRequired();
            b.Property(x => x.AttachmentObjectKey).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.SubjectCode, x.Topic, x.Difficulty, x.QuestionType });
        });

        modelBuilder.Entity<TestBlueprint>(b =>
        {
            b.ToTable("test_blueprints");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.SubjectCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.RulesJson).HasColumnType("jsonb").IsRequired();
        });

        modelBuilder.Entity<OnlineTestAttempt>(b =>
        {
            b.ToTable("online_test_attempts");
            b.HasKey(x => x.Id);
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.Property(x => x.AnswersJson).HasColumnType("jsonb").IsRequired();
            b.HasIndex(x => new { x.TenantId, x.ExamId, x.StudentId }).IsUnique();
            b.HasOne<EduCare.Modules.Exam.Domain.Exam>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.ExamId }).OnDelete(DeleteBehavior.Restrict);
        });

        base.OnModelCreating(modelBuilder);
    }
}
