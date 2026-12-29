-- Rollback V006: Reverts AutomationDbContext + CommunicationsDbContext


-- === Source: automation_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS ai_content_drafts_tenant_isolation ON public.ai_content_drafts;
DROP POLICY IF EXISTS ai_content_drafts_tenant_isolation_permissive ON public.ai_content_drafts;
DROP POLICY IF EXISTS ai_content_drafts_tenant_or_platform_scope ON public.ai_content_drafts;
DROP POLICY IF EXISTS ai_content_drafts_self_or_platform ON public.ai_content_drafts;
DROP POLICY IF EXISTS ai_content_drafts_tenant_or_self ON public.ai_content_drafts;
DROP POLICY IF EXISTS ai_content_drafts_read_scope ON public.ai_content_drafts;
DROP POLICY IF EXISTS ai_content_drafts_write_scope ON public.ai_content_drafts;
ALTER TABLE public.ai_content_drafts NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.ai_content_drafts DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS ai_tool_invocation_logs_tenant_isolation ON public.ai_tool_invocation_logs;
DROP POLICY IF EXISTS ai_tool_invocation_logs_tenant_isolation_permissive ON public.ai_tool_invocation_logs;
DROP POLICY IF EXISTS ai_tool_invocation_logs_tenant_or_platform_scope ON public.ai_tool_invocation_logs;
DROP POLICY IF EXISTS ai_tool_invocation_logs_self_or_platform ON public.ai_tool_invocation_logs;
DROP POLICY IF EXISTS ai_tool_invocation_logs_tenant_or_self ON public.ai_tool_invocation_logs;
DROP POLICY IF EXISTS ai_tool_invocation_logs_read_scope ON public.ai_tool_invocation_logs;
DROP POLICY IF EXISTS ai_tool_invocation_logs_write_scope ON public.ai_tool_invocation_logs;
ALTER TABLE public.ai_tool_invocation_logs NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.ai_tool_invocation_logs DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS approval_flow_templates_tenant_isolation ON public.approval_flow_templates;
DROP POLICY IF EXISTS approval_flow_templates_tenant_isolation_permissive ON public.approval_flow_templates;
DROP POLICY IF EXISTS approval_flow_templates_tenant_or_platform_scope ON public.approval_flow_templates;
DROP POLICY IF EXISTS approval_flow_templates_self_or_platform ON public.approval_flow_templates;
DROP POLICY IF EXISTS approval_flow_templates_tenant_or_self ON public.approval_flow_templates;
DROP POLICY IF EXISTS approval_flow_templates_read_scope ON public.approval_flow_templates;
DROP POLICY IF EXISTS approval_flow_templates_write_scope ON public.approval_flow_templates;
ALTER TABLE public.approval_flow_templates NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.approval_flow_templates DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS custom_field_definitions_tenant_isolation ON public.custom_field_definitions;
DROP POLICY IF EXISTS custom_field_definitions_tenant_isolation_permissive ON public.custom_field_definitions;
DROP POLICY IF EXISTS custom_field_definitions_tenant_or_platform_scope ON public.custom_field_definitions;
DROP POLICY IF EXISTS custom_field_definitions_self_or_platform ON public.custom_field_definitions;
DROP POLICY IF EXISTS custom_field_definitions_tenant_or_self ON public.custom_field_definitions;
DROP POLICY IF EXISTS custom_field_definitions_read_scope ON public.custom_field_definitions;
DROP POLICY IF EXISTS custom_field_definitions_write_scope ON public.custom_field_definitions;
ALTER TABLE public.custom_field_definitions NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.custom_field_definitions DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS custom_field_values_tenant_isolation ON public.custom_field_values;
DROP POLICY IF EXISTS custom_field_values_tenant_isolation_permissive ON public.custom_field_values;
DROP POLICY IF EXISTS custom_field_values_tenant_or_platform_scope ON public.custom_field_values;
DROP POLICY IF EXISTS custom_field_values_self_or_platform ON public.custom_field_values;
DROP POLICY IF EXISTS custom_field_values_tenant_or_self ON public.custom_field_values;
DROP POLICY IF EXISTS custom_field_values_read_scope ON public.custom_field_values;
DROP POLICY IF EXISTS custom_field_values_write_scope ON public.custom_field_values;
ALTER TABLE public.custom_field_values NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.custom_field_values DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS report_export_jobs_tenant_isolation ON public.report_export_jobs;
DROP POLICY IF EXISTS report_export_jobs_tenant_isolation_permissive ON public.report_export_jobs;
DROP POLICY IF EXISTS report_export_jobs_tenant_or_platform_scope ON public.report_export_jobs;
DROP POLICY IF EXISTS report_export_jobs_self_or_platform ON public.report_export_jobs;
DROP POLICY IF EXISTS report_export_jobs_tenant_or_self ON public.report_export_jobs;
DROP POLICY IF EXISTS report_export_jobs_read_scope ON public.report_export_jobs;
DROP POLICY IF EXISTS report_export_jobs_write_scope ON public.report_export_jobs;
ALTER TABLE public.report_export_jobs NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.report_export_jobs DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS workflow_definitions_tenant_isolation ON public.workflow_definitions;
DROP POLICY IF EXISTS workflow_definitions_tenant_isolation_permissive ON public.workflow_definitions;
DROP POLICY IF EXISTS workflow_definitions_tenant_or_platform_scope ON public.workflow_definitions;
DROP POLICY IF EXISTS workflow_definitions_self_or_platform ON public.workflow_definitions;
DROP POLICY IF EXISTS workflow_definitions_tenant_or_self ON public.workflow_definitions;
DROP POLICY IF EXISTS workflow_definitions_read_scope ON public.workflow_definitions;
DROP POLICY IF EXISTS workflow_definitions_write_scope ON public.workflow_definitions;
ALTER TABLE public.workflow_definitions NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.workflow_definitions DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS workflow_executions_tenant_isolation ON public.workflow_executions;
DROP POLICY IF EXISTS workflow_executions_tenant_isolation_permissive ON public.workflow_executions;
DROP POLICY IF EXISTS workflow_executions_tenant_or_platform_scope ON public.workflow_executions;
DROP POLICY IF EXISTS workflow_executions_self_or_platform ON public.workflow_executions;
DROP POLICY IF EXISTS workflow_executions_tenant_or_self ON public.workflow_executions;
DROP POLICY IF EXISTS workflow_executions_read_scope ON public.workflow_executions;
DROP POLICY IF EXISTS workflow_executions_write_scope ON public.workflow_executions;
ALTER TABLE public.workflow_executions NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.workflow_executions DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS workflow_step_executions_tenant_isolation ON public.workflow_step_executions;
DROP POLICY IF EXISTS workflow_step_executions_tenant_isolation_permissive ON public.workflow_step_executions;
DROP POLICY IF EXISTS workflow_step_executions_tenant_or_platform_scope ON public.workflow_step_executions;
DROP POLICY IF EXISTS workflow_step_executions_self_or_platform ON public.workflow_step_executions;
DROP POLICY IF EXISTS workflow_step_executions_tenant_or_self ON public.workflow_step_executions;
DROP POLICY IF EXISTS workflow_step_executions_read_scope ON public.workflow_step_executions;
DROP POLICY IF EXISTS workflow_step_executions_write_scope ON public.workflow_step_executions;
ALTER TABLE public.workflow_step_executions NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.workflow_step_executions DISABLE ROW LEVEL SECURITY;

DROP TABLE ai_content_drafts;

DROP TABLE ai_tool_invocation_logs;

DROP TABLE approval_flow_templates;

DROP TABLE custom_field_values;

DROP TABLE report_export_jobs;

DROP TABLE workflow_step_executions;

DROP TABLE custom_field_definitions;

DROP TABLE workflow_executions;

DROP TABLE workflow_definitions;

DELETE FROM public.__ef_migrations_automation
WHERE migration_id = '20261227221238_InitialAutomation';

COMMIT;



-- === Source: communications_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS in_app_notifications_tenant_isolation ON public.in_app_notifications;
DROP POLICY IF EXISTS in_app_notifications_tenant_isolation_permissive ON public.in_app_notifications;
DROP POLICY IF EXISTS in_app_notifications_tenant_or_platform_scope ON public.in_app_notifications;
DROP POLICY IF EXISTS in_app_notifications_self_or_platform ON public.in_app_notifications;
DROP POLICY IF EXISTS in_app_notifications_tenant_or_self ON public.in_app_notifications;
DROP POLICY IF EXISTS in_app_notifications_read_scope ON public.in_app_notifications;
DROP POLICY IF EXISTS in_app_notifications_write_scope ON public.in_app_notifications;
ALTER TABLE public.in_app_notifications NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.in_app_notifications DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS notices_tenant_isolation ON public.notices;
DROP POLICY IF EXISTS notices_tenant_isolation_permissive ON public.notices;
DROP POLICY IF EXISTS notices_tenant_or_platform_scope ON public.notices;
DROP POLICY IF EXISTS notices_self_or_platform ON public.notices;
DROP POLICY IF EXISTS notices_tenant_or_self ON public.notices;
DROP POLICY IF EXISTS notices_read_scope ON public.notices;
DROP POLICY IF EXISTS notices_write_scope ON public.notices;
ALTER TABLE public.notices NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.notices DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS notification_deliveries_tenant_isolation ON public.notification_deliveries;
DROP POLICY IF EXISTS notification_deliveries_tenant_isolation_permissive ON public.notification_deliveries;
DROP POLICY IF EXISTS notification_deliveries_tenant_or_platform_scope ON public.notification_deliveries;
DROP POLICY IF EXISTS notification_deliveries_self_or_platform ON public.notification_deliveries;
DROP POLICY IF EXISTS notification_deliveries_tenant_or_self ON public.notification_deliveries;
DROP POLICY IF EXISTS notification_deliveries_read_scope ON public.notification_deliveries;
DROP POLICY IF EXISTS notification_deliveries_write_scope ON public.notification_deliveries;
ALTER TABLE public.notification_deliveries NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.notification_deliveries DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS notification_preferences_tenant_isolation ON public.notification_preferences;
DROP POLICY IF EXISTS notification_preferences_tenant_isolation_permissive ON public.notification_preferences;
DROP POLICY IF EXISTS notification_preferences_tenant_or_platform_scope ON public.notification_preferences;
DROP POLICY IF EXISTS notification_preferences_self_or_platform ON public.notification_preferences;
DROP POLICY IF EXISTS notification_preferences_tenant_or_self ON public.notification_preferences;
DROP POLICY IF EXISTS notification_preferences_read_scope ON public.notification_preferences;
DROP POLICY IF EXISTS notification_preferences_write_scope ON public.notification_preferences;
ALTER TABLE public.notification_preferences NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.notification_preferences DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS notification_templates_tenant_isolation ON public.notification_templates;
DROP POLICY IF EXISTS notification_templates_tenant_isolation_permissive ON public.notification_templates;
DROP POLICY IF EXISTS notification_templates_tenant_or_platform_scope ON public.notification_templates;
DROP POLICY IF EXISTS notification_templates_self_or_platform ON public.notification_templates;
DROP POLICY IF EXISTS notification_templates_tenant_or_self ON public.notification_templates;
DROP POLICY IF EXISTS notification_templates_read_scope ON public.notification_templates;
DROP POLICY IF EXISTS notification_templates_write_scope ON public.notification_templates;
ALTER TABLE public.notification_templates NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.notification_templates DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS push_device_tokens_tenant_isolation ON public.push_device_tokens;
DROP POLICY IF EXISTS push_device_tokens_tenant_isolation_permissive ON public.push_device_tokens;
DROP POLICY IF EXISTS push_device_tokens_tenant_or_platform_scope ON public.push_device_tokens;
DROP POLICY IF EXISTS push_device_tokens_self_or_platform ON public.push_device_tokens;
DROP POLICY IF EXISTS push_device_tokens_tenant_or_self ON public.push_device_tokens;
DROP POLICY IF EXISTS push_device_tokens_read_scope ON public.push_device_tokens;
DROP POLICY IF EXISTS push_device_tokens_write_scope ON public.push_device_tokens;
ALTER TABLE public.push_device_tokens NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.push_device_tokens DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS safeguarded_messages_tenant_isolation ON public.safeguarded_messages;
DROP POLICY IF EXISTS safeguarded_messages_tenant_isolation_permissive ON public.safeguarded_messages;
DROP POLICY IF EXISTS safeguarded_messages_tenant_or_platform_scope ON public.safeguarded_messages;
DROP POLICY IF EXISTS safeguarded_messages_self_or_platform ON public.safeguarded_messages;
DROP POLICY IF EXISTS safeguarded_messages_tenant_or_self ON public.safeguarded_messages;
DROP POLICY IF EXISTS safeguarded_messages_read_scope ON public.safeguarded_messages;
DROP POLICY IF EXISTS safeguarded_messages_write_scope ON public.safeguarded_messages;
ALTER TABLE public.safeguarded_messages NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.safeguarded_messages DISABLE ROW LEVEL SECURITY;

DROP TABLE in_app_notifications;

DROP TABLE notices;

DROP TABLE notification_deliveries;

DROP TABLE notification_preferences;

DROP TABLE notification_templates;

DROP TABLE push_device_tokens;

DROP TABLE safeguarded_messages;

DELETE FROM public.__ef_migrations_communications
WHERE migration_id = '20261227215717_InitialCommunications';

COMMIT;


