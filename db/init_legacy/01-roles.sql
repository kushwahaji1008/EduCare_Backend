-- =============================================================================
-- EduCore PostgreSQL Role Bootstrap (SEC-TEN-002 / SRS §10.4)
-- Executed on initial DB bootstrap via docker-entrypoint-initdb.d or admin run.
-- Separates:
--   educore_owner    -> Owns schema/tables and runs EF Core migrations ONLY.
--   educore_app      -> Runtime API/worker role: NOSUPERUSER, NOBYPASSRLS, NO table ownership.
--   educore_readonly -> Read-only reporting role: NOSUPERUSER, NOBYPASSRLS.
-- Passwords MUST be injected via psql variables or env-based shell init script;
-- never hardcode production passwords in source control.
-- =============================================================================

\set owner_pw `echo "${EDUCORE_DB_OWNER_PASSWORD:-}"`
\set app_pw `echo "${EDUCORE_DB_APP_PASSWORD:-}"`
\set ro_pw `echo "${EDUCORE_DB_READONLY_PASSWORD:-}"`

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educore_owner') THEN
        CREATE ROLE educore_owner WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educore_app') THEN
        CREATE ROLE educore_app WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT NOBYPASSRLS;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educore_readonly') THEN
        CREATE ROLE educore_readonly WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT NOBYPASSRLS;
    END IF;
END
$$;

-- Apply passwords only when provided by runtime environment (never silent default)
SELECT format('ALTER ROLE educore_owner WITH PASSWORD %L', :'owner_pw')
WHERE length(:'owner_pw') > 0 \gexec

SELECT format('ALTER ROLE educore_app WITH PASSWORD %L', :'app_pw')
WHERE length(:'app_pw') > 0 \gexec

SELECT format('ALTER ROLE educore_readonly WITH PASSWORD %L', :'ro_pw')
WHERE length(:'ro_pw') > 0 \gexec

-- Restrict PUBLIC schema privileges (principle of least privilege)
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
REVOKE ALL ON DATABASE educore FROM PUBLIC;

GRANT CONNECT, TEMPORARY ON DATABASE educore TO educore_owner;
GRANT CONNECT ON DATABASE educore TO educore_app;
GRANT CONNECT ON DATABASE educore TO educore_readonly;

GRANT USAGE, CREATE ON SCHEMA public TO educore_owner;
GRANT USAGE ON SCHEMA public TO educore_app;
GRANT USAGE ON SCHEMA public TO educore_readonly;

-- Default privileges for tables created by educore_owner
ALTER DEFAULT PRIVILEGES FOR ROLE educore_owner IN SCHEMA public
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO educore_app;

ALTER DEFAULT PRIVILEGES FOR ROLE educore_owner IN SCHEMA public
    GRANT USAGE, SELECT ON SEQUENCES TO educore_app;

ALTER DEFAULT PRIVILEGES FOR ROLE educore_owner IN SCHEMA public
    GRANT SELECT ON TABLES TO educore_readonly;

-- Explicitly enforce UTC timezone on database (NFR-LOC-001)
ALTER DATABASE educore SET timezone TO 'UTC';
