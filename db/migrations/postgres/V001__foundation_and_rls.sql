-- =============================================================================
-- V001__foundation_and_rls.sql
-- Bootstraps non-owner roles, extensions, and FoundationDbContext (audit_logs,
-- outbox_messages, inbox_messages, dead_letter_messages) with FORCE RLS.
-- =============================================================================
-- =============================================================================
-- EduCare PostgreSQL Role Bootstrap (SEC-TEN-002 / SRS §10.4)
-- Executed on initial DB bootstrap via docker-entrypoint-initdb.d or admin run.
-- Separates:
--   educare_owner    -> Owns schema/tables and runs EF Core migrations ONLY.
--   educare_app      -> Runtime API/worker role: NOSUPERUSER, NOBYPASSRLS, NO table ownership.
--   educare_readonly -> Read-only reporting role: NOSUPERUSER, NOBYPASSRLS.
-- Passwords MUST be injected via psql variables or env-based shell init script;
-- never hardcode production passwords in source control.
-- =============================================================================

\set owner_pw `echo "${EDUCARE_DB_OWNER_PASSWORD:-}"`
\set app_pw `echo "${EDUCARE_DB_APP_PASSWORD:-}"`
\set ro_pw `echo "${EDUCARE_DB_READONLY_PASSWORD:-}"`

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_owner') THEN
        CREATE ROLE educare_owner WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
        CREATE ROLE educare_app WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT NOBYPASSRLS;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_readonly') THEN
        CREATE ROLE educare_readonly WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT NOBYPASSRLS;
    END IF;
END
$$;

-- Apply passwords only when provided by runtime environment (never silent default)
SELECT format('ALTER ROLE educare_owner WITH PASSWORD %L', :'owner_pw')
WHERE length(:'owner_pw') > 0 \gexec

SELECT format('ALTER ROLE educare_app WITH PASSWORD %L', :'app_pw')
WHERE length(:'app_pw') > 0 \gexec

SELECT format('ALTER ROLE educare_readonly WITH PASSWORD %L', :'ro_pw')
WHERE length(:'ro_pw') > 0 \gexec

-- Restrict PUBLIC schema privileges (principle of least privilege)
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
REVOKE ALL ON DATABASE educare FROM PUBLIC;

GRANT CONNECT, TEMPORARY ON DATABASE educare TO educare_owner;
GRANT CONNECT ON DATABASE educare TO educare_app;
GRANT CONNECT ON DATABASE educare TO educare_readonly;

GRANT USAGE, CREATE ON SCHEMA public TO educare_owner;
GRANT USAGE ON SCHEMA public TO educare_app;
GRANT USAGE ON SCHEMA public TO educare_readonly;

-- Default privileges for tables created by educare_owner
ALTER DEFAULT PRIVILEGES FOR ROLE educare_owner IN SCHEMA public
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO educare_app;

ALTER DEFAULT PRIVILEGES FOR ROLE educare_owner IN SCHEMA public
    GRANT USAGE, SELECT ON SEQUENCES TO educare_app;

ALTER DEFAULT PRIVILEGES FOR ROLE educare_owner IN SCHEMA public
    GRANT SELECT ON TABLES TO educare_readonly;

-- Explicitly enforce UTC timezone on database (NFR-LOC-001)
ALTER DATABASE educare SET timezone TO 'UTC';


-- =============================================================================
-- EduCare PostgreSQL Extensions Bootstrap
-- =============================================================================
CREATE EXTENSION IF NOT EXISTS pgcrypto;
CREATE EXTENSION IF NOT EXISTS citext;


-- Switch to educare_owner so Foundation tables are owned by the migration role,
-- not postgres superuser, and inherit default grants for educare_app.
SET ROLE educare_owner;
CREATE TABLE IF NOT EXISTS public.__ef_migrations_foundation (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_foundation PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227181425_InitialFoundation') THEN
    CREATE TABLE audit_logs (
        id uuid NOT NULL,
        tenant_id uuid,
        branch_id uuid,
        actor_user_id uuid,
        actor_type character varying(64) NOT NULL,
        action character varying(160) NOT NULL,
        resource_type character varying(120) NOT NULL,
        resource_id character varying(128) NOT NULL,
        outcome character varying(32) NOT NULL,
        reason character varying(1000),
        correlation_id character varying(128) NOT NULL,
        ip_address_hash character varying(128),
        metadata_json jsonb,
        occurred_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_audit_logs PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227181425_InitialFoundation') THEN
    CREATE TABLE outbox_messages (
        id uuid NOT NULL,
        tenant_id uuid,
        branch_id uuid,
        event_type character varying(200) NOT NULL,
        payload_json jsonb NOT NULL,
        correlation_id character varying(128) NOT NULL,
        trace_parent character varying(128),
        actor_id character varying(128),
        occurred_at_utc timestamptz NOT NULL,
        next_attempt_at_utc timestamptz NOT NULL,
        processed_at_utc timestamptz,
        status character varying(32) NOT NULL,
        attempt_count integer NOT NULL,
        last_error character varying(2000),
        CONSTRAINT pk_outbox_messages PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227181425_InitialFoundation') THEN
    CREATE INDEX ix_audit_logs_correlation ON audit_logs (correlation_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227181425_InitialFoundation') THEN
    CREATE INDEX ix_audit_logs_tenant_occurred ON audit_logs (tenant_id, occurred_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227181425_InitialFoundation') THEN
    CREATE INDEX ix_audit_logs_tenant_resource ON audit_logs (tenant_id, resource_type, resource_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227181425_InitialFoundation') THEN
    CREATE INDEX ix_outbox_messages_dispatch_queue ON outbox_messages (status, next_attempt_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227181425_InitialFoundation') THEN
    CREATE INDEX ix_outbox_messages_tenant_occurred ON outbox_messages (tenant_id, occurred_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227181425_InitialFoundation') THEN
    ALTER TABLE public.audit_logs ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.audit_logs FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS audit_logs_tenant_or_platform_scope ON public.audit_logs;
    CREATE POLICY audit_logs_tenant_or_platform_scope ON public.audit_logs
        FOR ALL
        USING (
            (tenant_id IS NOT NULL AND tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            OR (tenant_id IS NULL AND current_setting('app.platform_scope', true) = 'true')
        )
        WITH CHECK (
            (tenant_id IS NOT NULL AND tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            OR (tenant_id IS NULL AND current_setting('app.platform_scope', true) = 'true')
        );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227181425_InitialFoundation') THEN
    ALTER TABLE public.outbox_messages ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.outbox_messages FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS outbox_messages_tenant_or_platform_scope ON public.outbox_messages;
    CREATE POLICY outbox_messages_tenant_or_platform_scope ON public.outbox_messages
        FOR ALL
        USING (
            (tenant_id IS NOT NULL AND tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            OR (tenant_id IS NULL AND current_setting('app.platform_scope', true) = 'true')
        )
        WITH CHECK (
            (tenant_id IS NOT NULL AND tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            OR (tenant_id IS NULL AND current_setting('app.platform_scope', true) = 'true')
        );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227181425_InitialFoundation') THEN
    DO $$
    BEGIN
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
            REVOKE UPDATE, DELETE, TRUNCATE ON public.audit_logs FROM educare_app;
            GRANT SELECT, INSERT ON public.audit_logs TO educare_app;
        END IF;
    END
    $$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227181425_InitialFoundation') THEN
    INSERT INTO public.__ef_migrations_foundation (migration_id, product_version)
    VALUES ('20261227181425_InitialFoundation', '10.0.16');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227224939_AddInboxAndDeadLetter') THEN
    CREATE TABLE dead_letter_messages (
        id uuid NOT NULL,
        tenant_id uuid,
        original_outbox_message_id uuid NOT NULL,
        event_type character varying(200) NOT NULL,
        payload_json jsonb NOT NULL,
        correlation_id character varying(128) NOT NULL,
        attempt_count integer NOT NULL,
        last_error character varying(2000) NOT NULL,
        dead_lettered_at_utc timestamptz NOT NULL,
        is_replayed boolean NOT NULL,
        CONSTRAINT pk_dead_letter_messages PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227224939_AddInboxAndDeadLetter') THEN
    CREATE TABLE inbox_messages (
        id uuid NOT NULL,
        tenant_id uuid,
        message_key character varying(160) NOT NULL,
        consumer_name character varying(120) NOT NULL,
        event_type character varying(200) NOT NULL,
        processed_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_inbox_messages PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227224939_AddInboxAndDeadLetter') THEN
    CREATE INDEX ix_dead_letter_tenant_time ON dead_letter_messages (tenant_id, dead_lettered_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227224939_AddInboxAndDeadLetter') THEN
    CREATE UNIQUE INDEX ux_inbox_consumer_message ON inbox_messages (consumer_name, message_key);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227224939_AddInboxAndDeadLetter') THEN
    ALTER TABLE public.inbox_messages ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.inbox_messages FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS inbox_messages_tenant_or_platform_scope ON public.inbox_messages;
    CREATE POLICY inbox_messages_tenant_or_platform_scope ON public.inbox_messages
        FOR ALL
        USING (
            (tenant_id IS NOT NULL AND tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            OR (tenant_id IS NULL AND current_setting('app.platform_scope', true) = 'true')
        )
        WITH CHECK (
            (tenant_id IS NOT NULL AND tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            OR (tenant_id IS NULL AND current_setting('app.platform_scope', true) = 'true')
        );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227224939_AddInboxAndDeadLetter') THEN
    ALTER TABLE public.dead_letter_messages ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.dead_letter_messages FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS dead_letter_messages_tenant_or_platform_scope ON public.dead_letter_messages;
    CREATE POLICY dead_letter_messages_tenant_or_platform_scope ON public.dead_letter_messages
        FOR ALL
        USING (
            (tenant_id IS NOT NULL AND tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            OR (tenant_id IS NULL AND current_setting('app.platform_scope', true) = 'true')
        )
        WITH CHECK (
            (tenant_id IS NOT NULL AND tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            OR (tenant_id IS NULL AND current_setting('app.platform_scope', true) = 'true')
        );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261227224939_AddInboxAndDeadLetter') THEN
    INSERT INTO public.__ef_migrations_foundation (migration_id, product_version)
    VALUES ('20261227224939_AddInboxAndDeadLetter', '10.0.16');
    END IF;
END $EF$;
COMMIT;


RESET ROLE;