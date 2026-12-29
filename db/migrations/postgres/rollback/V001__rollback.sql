-- Rollback V001: Drops FoundationDbContext tables (roles/extensions retained safely)


-- === Source: foundation_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS inbox_messages_tenant_isolation ON public.inbox_messages;
DROP POLICY IF EXISTS inbox_messages_tenant_isolation_permissive ON public.inbox_messages;
DROP POLICY IF EXISTS inbox_messages_tenant_or_platform_scope ON public.inbox_messages;
DROP POLICY IF EXISTS inbox_messages_self_or_platform ON public.inbox_messages;
DROP POLICY IF EXISTS inbox_messages_tenant_or_self ON public.inbox_messages;
DROP POLICY IF EXISTS inbox_messages_read_scope ON public.inbox_messages;
DROP POLICY IF EXISTS inbox_messages_write_scope ON public.inbox_messages;
ALTER TABLE public.inbox_messages NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.inbox_messages DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS dead_letter_messages_tenant_isolation ON public.dead_letter_messages;
DROP POLICY IF EXISTS dead_letter_messages_tenant_isolation_permissive ON public.dead_letter_messages;
DROP POLICY IF EXISTS dead_letter_messages_tenant_or_platform_scope ON public.dead_letter_messages;
DROP POLICY IF EXISTS dead_letter_messages_self_or_platform ON public.dead_letter_messages;
DROP POLICY IF EXISTS dead_letter_messages_tenant_or_self ON public.dead_letter_messages;
DROP POLICY IF EXISTS dead_letter_messages_read_scope ON public.dead_letter_messages;
DROP POLICY IF EXISTS dead_letter_messages_write_scope ON public.dead_letter_messages;
ALTER TABLE public.dead_letter_messages NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.dead_letter_messages DISABLE ROW LEVEL SECURITY;

DROP TABLE dead_letter_messages;

DROP TABLE inbox_messages;

DELETE FROM public.__ef_migrations_foundation
WHERE migration_id = '20261227224939_AddInboxAndDeadLetter';

COMMIT;

START TRANSACTION;
DROP POLICY IF EXISTS audit_logs_tenant_isolation ON public.audit_logs;
DROP POLICY IF EXISTS audit_logs_tenant_isolation_permissive ON public.audit_logs;
DROP POLICY IF EXISTS audit_logs_tenant_or_platform_scope ON public.audit_logs;
DROP POLICY IF EXISTS audit_logs_self_or_platform ON public.audit_logs;
DROP POLICY IF EXISTS audit_logs_tenant_or_self ON public.audit_logs;
DROP POLICY IF EXISTS audit_logs_read_scope ON public.audit_logs;
DROP POLICY IF EXISTS audit_logs_write_scope ON public.audit_logs;
ALTER TABLE public.audit_logs NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.audit_logs DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS outbox_messages_tenant_isolation ON public.outbox_messages;
DROP POLICY IF EXISTS outbox_messages_tenant_isolation_permissive ON public.outbox_messages;
DROP POLICY IF EXISTS outbox_messages_tenant_or_platform_scope ON public.outbox_messages;
DROP POLICY IF EXISTS outbox_messages_self_or_platform ON public.outbox_messages;
DROP POLICY IF EXISTS outbox_messages_tenant_or_self ON public.outbox_messages;
DROP POLICY IF EXISTS outbox_messages_read_scope ON public.outbox_messages;
DROP POLICY IF EXISTS outbox_messages_write_scope ON public.outbox_messages;
ALTER TABLE public.outbox_messages NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.outbox_messages DISABLE ROW LEVEL SECURITY;

DROP TABLE audit_logs;

DROP TABLE outbox_messages;

DELETE FROM public.__ef_migrations_foundation
WHERE migration_id = '20261227181425_InitialFoundation';

COMMIT;


