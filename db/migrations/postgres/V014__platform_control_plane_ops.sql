START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    ALTER TABLE subscription_invoices ADD CONSTRAINT ak_subscription_invoices_tenant_id UNIQUE (tenant_id, id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE TABLE platform_notices (
        id uuid NOT NULL,
        title character varying(200) NOT NULL,
        body character varying(2000) NOT NULL,
        severity character varying(24) NOT NULL,
        is_published boolean NOT NULL,
        starts_at_utc timestamptz NOT NULL,
        ends_at_utc timestamptz,
        created_by_user_id uuid NOT NULL,
        created_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_platform_notices PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE TABLE platform_support_tickets (
        id uuid NOT NULL,
        ticket_number character varying(40) NOT NULL,
        tenant_id uuid NOT NULL,
        created_by_user_id uuid NOT NULL,
        created_by_email character varying(256) NOT NULL,
        assigned_to_user_id uuid,
        subject character varying(200) NOT NULL,
        category character varying(40) NOT NULL,
        priority character varying(24) NOT NULL,
        status character varying(32) NOT NULL,
        created_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        resolved_at_utc timestamptz,
        CONSTRAINT pk_platform_support_tickets PRIMARY KEY (id),
        CONSTRAINT ak_platform_support_tickets_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_platform_support_tickets_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE TABLE subscription_invoice_transactions (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        invoice_id uuid NOT NULL,
        transaction_type character varying(24) NOT NULL,
        status character varying(24) NOT NULL,
        amount numeric(19,4) NOT NULL,
        currency character varying(3) NOT NULL,
        payment_reference character varying(160),
        notes character varying(500),
        related_transaction_id uuid,
        requested_by_user_id uuid NOT NULL,
        approved_by_user_id uuid,
        created_at_utc timestamptz NOT NULL,
        decided_at_utc timestamptz,
        CONSTRAINT pk_subscription_invoice_transactions PRIMARY KEY (id),
        CONSTRAINT fk_subscription_invoice_transactions_subscription_invoices_ten FOREIGN KEY (tenant_id, invoice_id) REFERENCES subscription_invoices (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE TABLE platform_support_access_grants (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        ticket_id uuid NOT NULL,
        requested_by_user_id uuid NOT NULL,
        requested_by_email character varying(256) NOT NULL,
        approved_by_user_id uuid,
        revoked_by_user_id uuid,
        scope character varying(48) NOT NULL,
        reason character varying(500) NOT NULL,
        duration_minutes integer NOT NULL,
        status character varying(24) NOT NULL,
        decision_reason character varying(500),
        requested_at_utc timestamptz NOT NULL,
        decided_at_utc timestamptz,
        expires_at_utc timestamptz,
        revoked_at_utc timestamptz,
        CONSTRAINT pk_platform_support_access_grants PRIMARY KEY (id),
        CONSTRAINT fk_platform_support_access_grants_platform_support_tickets_ten FOREIGN KEY (tenant_id, ticket_id) REFERENCES platform_support_tickets (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE TABLE platform_support_ticket_messages (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        ticket_id uuid NOT NULL,
        author_user_id uuid NOT NULL,
        author_type character varying(24) NOT NULL,
        author_display_name character varying(160) NOT NULL,
        body character varying(4000) NOT NULL,
        is_internal_note boolean NOT NULL,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_platform_support_ticket_messages PRIMARY KEY (id),
        CONSTRAINT fk_platform_support_ticket_messages_platform_support_tickets_t FOREIGN KEY (tenant_id, ticket_id) REFERENCES platform_support_tickets (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE INDEX ix_platform_notices_is_published_starts_at_utc_ends_at_utc ON platform_notices (is_published, starts_at_utc, ends_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE INDEX ix_platform_support_access_grants_tenant_id_status_expires_at_ ON platform_support_access_grants (tenant_id, status, expires_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE INDEX ix_platform_support_access_grants_tenant_id_ticket_id ON platform_support_access_grants (tenant_id, ticket_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE INDEX ix_platform_support_ticket_messages_tenant_id_ticket_id_create ON platform_support_ticket_messages (tenant_id, ticket_id, created_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE INDEX ix_platform_support_tickets_tenant_id_status_updated_at_utc ON platform_support_tickets (tenant_id, status, updated_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE UNIQUE INDEX ix_platform_support_tickets_ticket_number ON platform_support_tickets (ticket_number);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE INDEX ix_subscription_invoice_transactions_related_transaction_id ON subscription_invoice_transactions (related_transaction_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE INDEX ix_subscription_invoice_transactions_status_transaction_type ON subscription_invoice_transactions (status, transaction_type);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE INDEX ix_subscription_invoice_transactions_tenant_id_invoice_id_crea ON subscription_invoice_transactions (tenant_id, invoice_id, created_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    CREATE SEQUENCE IF NOT EXISTS public.support_ticket_seq START 1 INCREMENT 1;
    CREATE SEQUENCE IF NOT EXISTS public.saas_invoice_seq START 1 INCREMENT 1;

    ALTER TABLE public.platform_support_access_grants
        ADD CONSTRAINT ck_support_access_grants_duration CHECK (duration_minutes BETWEEN 15 AND 240);
    ALTER TABLE public.subscription_invoice_transactions
        ADD CONSTRAINT ck_subscription_invoice_transactions_amount_pos CHECK (amount > 0);

    DO $$
    DECLARE
        v_tbl text;
    BEGIN
        FOREACH v_tbl IN ARRAY ARRAY[
            'platform_support_tickets',
            'platform_support_ticket_messages',
            'platform_support_access_grants',
            'subscription_invoice_transactions'
        ]
        LOOP
            EXECUTE format('ALTER TABLE public.%I ENABLE ROW LEVEL SECURITY;', v_tbl);
            EXECUTE format('ALTER TABLE public.%I FORCE ROW LEVEL SECURITY;', v_tbl);
            EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I;', v_tbl || '_isolation', v_tbl);
            EXECUTE format(
                'CREATE POLICY %I ON public.%I USING (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid OR current_setting(''app.platform_scope'', true) = ''true'') WITH CHECK (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid OR current_setting(''app.platform_scope'', true) = ''true'');',
                v_tbl || '_isolation', v_tbl);
        END LOOP;

        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
            GRANT USAGE, SELECT ON SEQUENCE public.support_ticket_seq TO educare_app;
            GRANT USAGE, SELECT ON SEQUENCE public.saas_invoice_seq TO educare_app;
            GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE
                public.platform_support_tickets,
                public.platform_support_ticket_messages,
                public.platform_support_access_grants,
                public.platform_notices
                TO educare_app;
            GRANT SELECT, INSERT ON TABLE public.subscription_invoice_transactions TO educare_app;
            REVOKE UPDATE, DELETE, TRUNCATE ON TABLE public.subscription_invoice_transactions FROM educare_app;
        END IF;
    END
    $$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228205352_AddPlatformControlPlaneOps') THEN
    INSERT INTO public.__ef_migrations_platform (migration_id, product_version)
    VALUES ('20261228205352_AddPlatformControlPlaneOps', '10.0.16');
    END IF;
END $EF$;
COMMIT;

