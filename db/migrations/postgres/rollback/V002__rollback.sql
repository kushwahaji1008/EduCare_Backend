-- Rollback V002: Reverts IdentityDbContext + PlatformDbContext


-- === Source: identity_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS email_verification_tokens_scope ON public.email_verification_tokens;

DROP POLICY IF EXISTS email_verification_tokens_tenant_isolation ON public.email_verification_tokens;
DROP POLICY IF EXISTS email_verification_tokens_tenant_isolation_permissive ON public.email_verification_tokens;
DROP POLICY IF EXISTS email_verification_tokens_tenant_or_platform_scope ON public.email_verification_tokens;
DROP POLICY IF EXISTS email_verification_tokens_self_or_platform ON public.email_verification_tokens;
DROP POLICY IF EXISTS email_verification_tokens_tenant_or_self ON public.email_verification_tokens;
DROP POLICY IF EXISTS email_verification_tokens_read_scope ON public.email_verification_tokens;
DROP POLICY IF EXISTS email_verification_tokens_write_scope ON public.email_verification_tokens;
ALTER TABLE public.email_verification_tokens NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.email_verification_tokens DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS security_policies_tenant_isolation ON public.security_policies;
DROP POLICY IF EXISTS security_policies_tenant_isolation_permissive ON public.security_policies;
DROP POLICY IF EXISTS security_policies_tenant_or_platform_scope ON public.security_policies;
DROP POLICY IF EXISTS security_policies_self_or_platform ON public.security_policies;
DROP POLICY IF EXISTS security_policies_tenant_or_self ON public.security_policies;
DROP POLICY IF EXISTS security_policies_read_scope ON public.security_policies;
DROP POLICY IF EXISTS security_policies_write_scope ON public.security_policies;
ALTER TABLE public.security_policies NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.security_policies DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS user_branch_access_tenant_isolation ON public.user_branch_access;
DROP POLICY IF EXISTS user_branch_access_tenant_isolation_permissive ON public.user_branch_access;
DROP POLICY IF EXISTS user_branch_access_tenant_or_platform_scope ON public.user_branch_access;
DROP POLICY IF EXISTS user_branch_access_self_or_platform ON public.user_branch_access;
DROP POLICY IF EXISTS user_branch_access_tenant_or_self ON public.user_branch_access;
DROP POLICY IF EXISTS user_branch_access_read_scope ON public.user_branch_access;
DROP POLICY IF EXISTS user_branch_access_write_scope ON public.user_branch_access;
ALTER TABLE public.user_branch_access NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.user_branch_access DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS user_roles_tenant_isolation ON public.user_roles;
DROP POLICY IF EXISTS user_roles_tenant_isolation_permissive ON public.user_roles;
DROP POLICY IF EXISTS user_roles_tenant_or_platform_scope ON public.user_roles;
DROP POLICY IF EXISTS user_roles_self_or_platform ON public.user_roles;
DROP POLICY IF EXISTS user_roles_tenant_or_self ON public.user_roles;
DROP POLICY IF EXISTS user_roles_read_scope ON public.user_roles;
DROP POLICY IF EXISTS user_roles_write_scope ON public.user_roles;
ALTER TABLE public.user_roles NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.user_roles DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS roles_tenant_isolation ON public.roles;
DROP POLICY IF EXISTS roles_tenant_isolation_permissive ON public.roles;
DROP POLICY IF EXISTS roles_tenant_or_platform_scope ON public.roles;
DROP POLICY IF EXISTS roles_self_or_platform ON public.roles;
DROP POLICY IF EXISTS roles_tenant_or_self ON public.roles;
DROP POLICY IF EXISTS roles_read_scope ON public.roles;
DROP POLICY IF EXISTS roles_write_scope ON public.roles;
ALTER TABLE public.roles NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.roles DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS user_tenant_memberships_tenant_isolation ON public.user_tenant_memberships;
DROP POLICY IF EXISTS user_tenant_memberships_tenant_isolation_permissive ON public.user_tenant_memberships;
DROP POLICY IF EXISTS user_tenant_memberships_tenant_or_platform_scope ON public.user_tenant_memberships;
DROP POLICY IF EXISTS user_tenant_memberships_self_or_platform ON public.user_tenant_memberships;
DROP POLICY IF EXISTS user_tenant_memberships_tenant_or_self ON public.user_tenant_memberships;
DROP POLICY IF EXISTS user_tenant_memberships_read_scope ON public.user_tenant_memberships;
DROP POLICY IF EXISTS user_tenant_memberships_write_scope ON public.user_tenant_memberships;
ALTER TABLE public.user_tenant_memberships NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.user_tenant_memberships DISABLE ROW LEVEL SECURITY;

DROP TABLE email_verification_tokens;

DROP TABLE password_reset_tokens;

DROP TABLE refresh_tokens;

DROP TABLE role_permissions;

DROP TABLE security_policies;

DROP TABLE user_branch_access;

DROP TABLE user_mfa_methods;

DROP TABLE user_mfa_recovery_codes;

DROP TABLE user_roles;

DROP TABLE user_sessions;

DROP TABLE permissions;

DROP TABLE roles;

DROP TABLE user_tenant_memberships;

DROP TABLE users;

DELETE FROM public.__ef_migrations_identity
WHERE migration_id = '20261227210344_InitialIdentity';

COMMIT;



-- === Source: platform_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS admission_number_sequences_tenant_isolation ON public.admission_number_sequences;
DROP POLICY IF EXISTS admission_number_sequences_tenant_isolation_permissive ON public.admission_number_sequences;
DROP POLICY IF EXISTS admission_number_sequences_tenant_or_platform_scope ON public.admission_number_sequences;
DROP POLICY IF EXISTS admission_number_sequences_self_or_platform ON public.admission_number_sequences;
DROP POLICY IF EXISTS admission_number_sequences_tenant_or_self ON public.admission_number_sequences;
DROP POLICY IF EXISTS admission_number_sequences_read_scope ON public.admission_number_sequences;
DROP POLICY IF EXISTS admission_number_sequences_write_scope ON public.admission_number_sequences;
ALTER TABLE public.admission_number_sequences NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.admission_number_sequences DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_templates_tenant_isolation ON public.tenant_templates;
DROP POLICY IF EXISTS tenant_templates_tenant_isolation_permissive ON public.tenant_templates;
DROP POLICY IF EXISTS tenant_templates_tenant_or_platform_scope ON public.tenant_templates;
DROP POLICY IF EXISTS tenant_templates_self_or_platform ON public.tenant_templates;
DROP POLICY IF EXISTS tenant_templates_tenant_or_self ON public.tenant_templates;
DROP POLICY IF EXISTS tenant_templates_read_scope ON public.tenant_templates;
DROP POLICY IF EXISTS tenant_templates_write_scope ON public.tenant_templates;
ALTER TABLE public.tenant_templates NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.tenant_templates DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS institution_holidays_tenant_isolation ON public.institution_holidays;
DROP POLICY IF EXISTS institution_holidays_tenant_isolation_permissive ON public.institution_holidays;
DROP POLICY IF EXISTS institution_holidays_tenant_or_platform_scope ON public.institution_holidays;
DROP POLICY IF EXISTS institution_holidays_self_or_platform ON public.institution_holidays;
DROP POLICY IF EXISTS institution_holidays_tenant_or_self ON public.institution_holidays;
DROP POLICY IF EXISTS institution_holidays_read_scope ON public.institution_holidays;
DROP POLICY IF EXISTS institution_holidays_write_scope ON public.institution_holidays;
ALTER TABLE public.institution_holidays NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.institution_holidays DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_domains_tenant_isolation ON public.tenant_domains;
DROP POLICY IF EXISTS tenant_domains_tenant_isolation_permissive ON public.tenant_domains;
DROP POLICY IF EXISTS tenant_domains_tenant_or_platform_scope ON public.tenant_domains;
DROP POLICY IF EXISTS tenant_domains_self_or_platform ON public.tenant_domains;
DROP POLICY IF EXISTS tenant_domains_tenant_or_self ON public.tenant_domains;
DROP POLICY IF EXISTS tenant_domains_read_scope ON public.tenant_domains;
DROP POLICY IF EXISTS tenant_domains_write_scope ON public.tenant_domains;
ALTER TABLE public.tenant_domains NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.tenant_domains DISABLE ROW LEVEL SECURITY;

DROP TABLE admission_number_sequences;

DROP TABLE institution_holidays;

DROP TABLE tenant_domains;

DROP TABLE tenant_templates;

DELETE FROM public.__ef_migrations_platform
WHERE migration_id = '20261227211603_R2OrgExtensions';

COMMIT;

START TRANSACTION;
DROP POLICY IF EXISTS data_export_jobs_tenant_isolation ON public.data_export_jobs;
DROP POLICY IF EXISTS data_export_jobs_tenant_isolation_permissive ON public.data_export_jobs;
DROP POLICY IF EXISTS data_export_jobs_tenant_or_platform_scope ON public.data_export_jobs;
DROP POLICY IF EXISTS data_export_jobs_self_or_platform ON public.data_export_jobs;
DROP POLICY IF EXISTS data_export_jobs_tenant_or_self ON public.data_export_jobs;
DROP POLICY IF EXISTS data_export_jobs_read_scope ON public.data_export_jobs;
DROP POLICY IF EXISTS data_export_jobs_write_scope ON public.data_export_jobs;
ALTER TABLE public.data_export_jobs NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.data_export_jobs DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_offboarding_requests_tenant_isolation ON public.tenant_offboarding_requests;
DROP POLICY IF EXISTS tenant_offboarding_requests_tenant_isolation_permissive ON public.tenant_offboarding_requests;
DROP POLICY IF EXISTS tenant_offboarding_requests_tenant_or_platform_scope ON public.tenant_offboarding_requests;
DROP POLICY IF EXISTS tenant_offboarding_requests_self_or_platform ON public.tenant_offboarding_requests;
DROP POLICY IF EXISTS tenant_offboarding_requests_tenant_or_self ON public.tenant_offboarding_requests;
DROP POLICY IF EXISTS tenant_offboarding_requests_read_scope ON public.tenant_offboarding_requests;
DROP POLICY IF EXISTS tenant_offboarding_requests_write_scope ON public.tenant_offboarding_requests;
ALTER TABLE public.tenant_offboarding_requests NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.tenant_offboarding_requests DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_invitations_tenant_isolation ON public.tenant_invitations;
DROP POLICY IF EXISTS tenant_invitations_tenant_isolation_permissive ON public.tenant_invitations;
DROP POLICY IF EXISTS tenant_invitations_tenant_or_platform_scope ON public.tenant_invitations;
DROP POLICY IF EXISTS tenant_invitations_self_or_platform ON public.tenant_invitations;
DROP POLICY IF EXISTS tenant_invitations_tenant_or_self ON public.tenant_invitations;
DROP POLICY IF EXISTS tenant_invitations_read_scope ON public.tenant_invitations;
DROP POLICY IF EXISTS tenant_invitations_write_scope ON public.tenant_invitations;
ALTER TABLE public.tenant_invitations NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.tenant_invitations DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS subscription_invoices_tenant_isolation ON public.subscription_invoices;
DROP POLICY IF EXISTS subscription_invoices_tenant_isolation_permissive ON public.subscription_invoices;
DROP POLICY IF EXISTS subscription_invoices_tenant_or_platform_scope ON public.subscription_invoices;
DROP POLICY IF EXISTS subscription_invoices_self_or_platform ON public.subscription_invoices;
DROP POLICY IF EXISTS subscription_invoices_tenant_or_self ON public.subscription_invoices;
DROP POLICY IF EXISTS subscription_invoices_read_scope ON public.subscription_invoices;
DROP POLICY IF EXISTS subscription_invoices_write_scope ON public.subscription_invoices;
ALTER TABLE public.subscription_invoices NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.subscription_invoices DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_usage_tenant_isolation ON public.tenant_usage;
DROP POLICY IF EXISTS tenant_usage_tenant_isolation_permissive ON public.tenant_usage;
DROP POLICY IF EXISTS tenant_usage_tenant_or_platform_scope ON public.tenant_usage;
DROP POLICY IF EXISTS tenant_usage_self_or_platform ON public.tenant_usage;
DROP POLICY IF EXISTS tenant_usage_tenant_or_self ON public.tenant_usage;
DROP POLICY IF EXISTS tenant_usage_read_scope ON public.tenant_usage;
DROP POLICY IF EXISTS tenant_usage_write_scope ON public.tenant_usage;
ALTER TABLE public.tenant_usage NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.tenant_usage DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS feature_entitlements_tenant_isolation ON public.feature_entitlements;
DROP POLICY IF EXISTS feature_entitlements_tenant_isolation_permissive ON public.feature_entitlements;
DROP POLICY IF EXISTS feature_entitlements_tenant_or_platform_scope ON public.feature_entitlements;
DROP POLICY IF EXISTS feature_entitlements_self_or_platform ON public.feature_entitlements;
DROP POLICY IF EXISTS feature_entitlements_tenant_or_self ON public.feature_entitlements;
DROP POLICY IF EXISTS feature_entitlements_read_scope ON public.feature_entitlements;
DROP POLICY IF EXISTS feature_entitlements_write_scope ON public.feature_entitlements;
ALTER TABLE public.feature_entitlements NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.feature_entitlements DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_subscriptions_tenant_isolation ON public.tenant_subscriptions;
DROP POLICY IF EXISTS tenant_subscriptions_tenant_isolation_permissive ON public.tenant_subscriptions;
DROP POLICY IF EXISTS tenant_subscriptions_tenant_or_platform_scope ON public.tenant_subscriptions;
DROP POLICY IF EXISTS tenant_subscriptions_self_or_platform ON public.tenant_subscriptions;
DROP POLICY IF EXISTS tenant_subscriptions_tenant_or_self ON public.tenant_subscriptions;
DROP POLICY IF EXISTS tenant_subscriptions_read_scope ON public.tenant_subscriptions;
DROP POLICY IF EXISTS tenant_subscriptions_write_scope ON public.tenant_subscriptions;
ALTER TABLE public.tenant_subscriptions NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.tenant_subscriptions DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_onboarding_steps_tenant_isolation ON public.tenant_onboarding_steps;
DROP POLICY IF EXISTS tenant_onboarding_steps_tenant_isolation_permissive ON public.tenant_onboarding_steps;
DROP POLICY IF EXISTS tenant_onboarding_steps_tenant_or_platform_scope ON public.tenant_onboarding_steps;
DROP POLICY IF EXISTS tenant_onboarding_steps_self_or_platform ON public.tenant_onboarding_steps;
DROP POLICY IF EXISTS tenant_onboarding_steps_tenant_or_self ON public.tenant_onboarding_steps;
DROP POLICY IF EXISTS tenant_onboarding_steps_read_scope ON public.tenant_onboarding_steps;
DROP POLICY IF EXISTS tenant_onboarding_steps_write_scope ON public.tenant_onboarding_steps;
ALTER TABLE public.tenant_onboarding_steps NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.tenant_onboarding_steps DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS branches_tenant_isolation ON public.branches;
DROP POLICY IF EXISTS branches_tenant_isolation_permissive ON public.branches;
DROP POLICY IF EXISTS branches_tenant_or_platform_scope ON public.branches;
DROP POLICY IF EXISTS branches_self_or_platform ON public.branches;
DROP POLICY IF EXISTS branches_tenant_or_self ON public.branches;
DROP POLICY IF EXISTS branches_read_scope ON public.branches;
DROP POLICY IF EXISTS branches_write_scope ON public.branches;
ALTER TABLE public.branches NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.branches DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_settings_tenant_isolation ON public.tenant_settings;
DROP POLICY IF EXISTS tenant_settings_tenant_isolation_permissive ON public.tenant_settings;
DROP POLICY IF EXISTS tenant_settings_tenant_or_platform_scope ON public.tenant_settings;
DROP POLICY IF EXISTS tenant_settings_self_or_platform ON public.tenant_settings;
DROP POLICY IF EXISTS tenant_settings_tenant_or_self ON public.tenant_settings;
DROP POLICY IF EXISTS tenant_settings_read_scope ON public.tenant_settings;
DROP POLICY IF EXISTS tenant_settings_write_scope ON public.tenant_settings;
ALTER TABLE public.tenant_settings NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.tenant_settings DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenants_tenant_isolation ON public.tenants;
DROP POLICY IF EXISTS tenants_tenant_isolation_permissive ON public.tenants;
DROP POLICY IF EXISTS tenants_tenant_or_platform_scope ON public.tenants;
DROP POLICY IF EXISTS tenants_self_or_platform ON public.tenants;
DROP POLICY IF EXISTS tenants_tenant_or_self ON public.tenants;
DROP POLICY IF EXISTS tenants_read_scope ON public.tenants;
DROP POLICY IF EXISTS tenants_write_scope ON public.tenants;
ALTER TABLE public.tenants NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.tenants DISABLE ROW LEVEL SECURITY;

DROP TABLE data_export_jobs;

DROP TABLE feature_entitlements;

DROP TABLE plan_features;

DROP TABLE subscription_addons;

DROP TABLE subscription_invoices;

DROP TABLE tenant_invitations;

DROP TABLE tenant_offboarding_requests;

DROP TABLE tenant_onboarding_steps;

DROP TABLE tenant_settings;

DROP TABLE tenant_usage;

DROP TABLE tenant_subscriptions;

DROP TABLE branches;

DROP TABLE subscription_plans;

DROP TABLE tenants;

DELETE FROM public.__ef_migrations_platform
WHERE migration_id = '20261227210334_InitialPlatform';

COMMIT;


