using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Analytics.Domain;
using EduCare.Modules.Automation.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Automation.Persistence;

public sealed class AutomationDbContext(
    DbContextOptions<AutomationDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCareDbContextBase(options, clock, currentActor)
{
    public DbSet<CustomFieldDefinition> CustomFieldDefinitions => Set<CustomFieldDefinition>();
    public DbSet<CustomFieldValue> CustomFieldValues => Set<CustomFieldValue>();
    public DbSet<ApprovalFlowTemplate> ApprovalFlowTemplates => Set<ApprovalFlowTemplate>();
    public DbSet<WorkflowDefinition> WorkflowDefinitions => Set<WorkflowDefinition>();
    public DbSet<WorkflowExecution> WorkflowExecutions => Set<WorkflowExecution>();
    public DbSet<WorkflowStepExecution> WorkflowStepExecutions => Set<WorkflowStepExecution>();
    public DbSet<ReportExportJob> ReportExportJobs => Set<ReportExportJob>();
    public DbSet<AiContentDraft> AiContentDrafts => Set<AiContentDraft>();
    public DbSet<AiToolInvocationLog> AiToolInvocationLogs => Set<AiToolInvocationLog>();
    public DbSet<SavedReport> SavedReports => Set<SavedReport>();
    public DbSet<AutomationRule> AutomationRules => Set<AutomationRule>();
    public DbSet<AutomationExecutionLog> AutomationExecutionLogs => Set<AutomationExecutionLog>();
    public DbSet<AiUsageLog> AiUsageLogs => Set<AiUsageLog>();
    public DbSet<TenantAiQuota> TenantAiQuotas => Set<TenantAiQuota>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CustomFieldDefinition>(b =>
        {
            b.ToTable("custom_field_definitions"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_custom_field_definitions_tenant_id");
            b.Property(x => x.EntityType).HasMaxLength(64).IsRequired();
            b.Property(x => x.FieldKey).HasMaxLength(64).IsRequired();
            b.Property(x => x.Label).HasMaxLength(120).IsRequired();
            b.Property(x => x.DataType).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.Property(x => x.OptionsJson).HasColumnType("jsonb");
            b.Property(x => x.ReadPermissionCode).HasMaxLength(80);
            b.HasIndex(x => new { x.TenantId, x.EntityType, x.FieldKey }).IsUnique();
        });

        modelBuilder.Entity<CustomFieldValue>(b =>
        {
            b.ToTable("custom_field_values"); b.HasKey(x => x.Id);
            b.Property(x => x.ValueJson).HasColumnType("jsonb").IsRequired();
            b.HasIndex(x => new { x.TenantId, x.CustomFieldDefinitionId, x.EntityId }).IsUnique();
            b.HasOne<CustomFieldDefinition>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.CustomFieldDefinitionId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ApprovalFlowTemplate>(b =>
        {
            b.ToTable("approval_flow_templates"); b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.EntityType).HasMaxLength(64).IsRequired();
            b.Property(x => x.StepsJson).HasColumnType("jsonb").IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<WorkflowDefinition>(b =>
        {
            b.ToTable("workflow_definitions"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_workflow_definitions_tenant_id");
            b.Property(x => x.Code).HasMaxLength(64).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.TriggerType).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.Property(x => x.EventTypeOrCron).HasMaxLength(128).IsRequired();
            b.Property(x => x.ConditionsJson).HasColumnType("jsonb").IsRequired();
            b.Property(x => x.ActionsJson).HasColumnType("jsonb").IsRequired();
            b.Property(x => x.ServiceIdentity).HasMaxLength(80).IsRequired();
            b.Property(x => x.BoundedPermissionCsv).HasMaxLength(500).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code, x.Version }).IsUnique();
        });

        modelBuilder.Entity<WorkflowExecution>(b =>
        {
            b.ToTable("workflow_executions"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_workflow_executions_tenant_id");
            b.Property(x => x.TriggerRef).HasMaxLength(160).IsRequired();
            b.Property(x => x.ServiceIdentity).HasMaxLength(80).IsRequired();
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.Property(x => x.ErrorDiagnostics).HasMaxLength(1000);
            b.HasOne<WorkflowDefinition>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.WorkflowDefinitionId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<WorkflowStepExecution>(b =>
        {
            b.ToTable("workflow_step_executions"); b.HasKey(x => x.Id);
            b.Property(x => x.ActionType).HasMaxLength(80).IsRequired();
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.Property(x => x.Diagnostics).HasMaxLength(1000);
            b.HasOne<WorkflowExecution>().WithMany(x => x.Steps).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.WorkflowExecutionId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ReportExportJob>(b =>
        {
            b.ToTable("report_export_jobs"); b.HasKey(x => x.Id);
            b.Property(x => x.ReportType).HasMaxLength(64).IsRequired();
            b.Property(x => x.Format).HasMaxLength(10).IsRequired();
            b.Property(x => x.FiltersJson).HasColumnType("jsonb").IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.WatermarkText).HasMaxLength(300).IsRequired();
            b.Property(x => x.OutputObjectKey).HasMaxLength(500);
            b.Property(x => x.ErrorMessage).HasMaxLength(1000);
            b.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
        });

        modelBuilder.Entity<AiContentDraft>(b =>
        {
            b.ToTable("ai_content_drafts"); b.HasKey(x => x.Id);
            b.Property(x => x.ContentType).HasMaxLength(40).IsRequired();
            b.Property(x => x.PromptSummary).HasMaxLength(500).IsRequired();
            b.Property(x => x.GeneratedContent).HasMaxLength(8000).IsRequired();
            b.Property(x => x.ProviderModel).HasMaxLength(80).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        });

        modelBuilder.Entity<AiToolInvocationLog>(b =>
        {
            b.ToTable("ai_tool_invocation_logs"); b.HasKey(x => x.Id);
            b.Property(x => x.ToolName).HasMaxLength(80).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.InvokedAtUtc });
        });

        modelBuilder.Entity<SavedReport>(b =>
        {
            b.ToTable("saved_reports"); b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(140).IsRequired();
            b.Property(x => x.ReportType).HasMaxLength(60).IsRequired();
            b.Property(x => x.FiltersJson).HasColumnType("jsonb").IsRequired();
            b.Property(x => x.ColumnsJson).HasColumnType("jsonb").IsRequired();
            b.Property(x => x.ScheduleCron).HasMaxLength(60);
            b.HasIndex(x => new { x.TenantId, x.OwnerUserId });
        });

        modelBuilder.Entity<AutomationRule>(b =>
        {
            b.ToTable("automation_rules"); b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(140).IsRequired();
            b.Property(x => x.TriggerType).HasMaxLength(20).IsRequired();
            b.Property(x => x.TriggerKey).HasMaxLength(80).IsRequired();
            b.Property(x => x.ConditionsJson).HasColumnType("jsonb").IsRequired();
            b.Property(x => x.ActionsJson).HasColumnType("jsonb").IsRequired();
            b.HasIndex(x => new { x.TenantId, x.TriggerKey, x.IsActive });
        });

        modelBuilder.Entity<AutomationExecutionLog>(b =>
        {
            b.ToTable("automation_execution_logs"); b.HasKey(x => x.Id);
            b.Property(x => x.TriggerPayloadJson).HasColumnType("jsonb").IsRequired();
            b.Property(x => x.Status).HasMaxLength(20).IsRequired();
            b.Property(x => x.ErrorMessage).HasMaxLength(1000);
            b.HasIndex(x => new { x.TenantId, x.RuleId, x.ExecutedAtUtc });
        });

        modelBuilder.Entity<AiUsageLog>(b =>
        {
            b.ToTable("ai_usage_logs"); b.HasKey(x => x.Id);
            b.Property(x => x.FeatureType).HasMaxLength(40).IsRequired();
            b.Property(x => x.PromptSummary).HasMaxLength(500).IsRequired();
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<TenantAiQuota>(b =>
        {
            b.ToTable("tenant_ai_quotas", t => t.HasCheckConstraint("ck_tenant_ai_quotas_non_negative", "tokens_used_current_month >= 0"));
            b.HasKey(x => x.TenantId);
            b.Property(x => x.PeriodKey).HasMaxLength(10).IsRequired();
        });

        base.OnModelCreating(modelBuilder);
    }
}
