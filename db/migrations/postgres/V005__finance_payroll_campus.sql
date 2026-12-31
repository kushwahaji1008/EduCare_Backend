-- V005: FinanceDbContext + PayrollDbContext + CampusDbContext


-- === Source: finance_up.sql ===
CREATE TABLE IF NOT EXISTS public.__ef_migrations_finance (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_finance PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE accounts (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(32) NOT NULL,
        name character varying(160) NOT NULL,
        account_type character varying(24) NOT NULL,
        is_active boolean NOT NULL,
        CONSTRAINT pk_accounts PRIMARY KEY (id),
        CONSTRAINT ak_accounts_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE expenses (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        vendor_id uuid,
        category character varying(80) NOT NULL,
        description character varying(500) NOT NULL,
        currency character varying(3) NOT NULL,
        amount numeric(19,4) NOT NULL,
        expense_date date NOT NULL,
        journal_entry_id uuid,
        recorded_by_user_id uuid NOT NULL,
        recorded_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_expenses PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE fee_categories (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(120) NOT NULL,
        is_active boolean NOT NULL,
        CONSTRAINT pk_fee_categories PRIMARY KEY (id),
        CONSTRAINT ak_fee_categories_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE fee_invoices (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        student_id uuid NOT NULL,
        invoice_number character varying(64) NOT NULL,
        currency character varying(3) NOT NULL,
        issue_date date NOT NULL,
        due_date date NOT NULL,
        is_voided boolean NOT NULL,
        void_reason character varying(500),
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_fee_invoices PRIMARY KEY (id),
        CONSTRAINT ak_fee_invoices_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE fee_ledger_entries (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        student_id uuid NOT NULL,
        entry_type character varying(40) NOT NULL,
        reference_id character varying(128) NOT NULL,
        currency character varying(3) NOT NULL,
        debit_amount numeric(19,4) NOT NULL,
        credit_amount numeric(19,4) NOT NULL,
        occurred_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_fee_ledger_entries PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE fee_structures (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(160) NOT NULL,
        currency character varying(3) NOT NULL,
        is_active boolean NOT NULL,
        CONSTRAINT pk_fee_structures PRIMARY KEY (id),
        CONSTRAINT ak_fee_structures_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE journal_entries (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        entry_number character varying(64) NOT NULL,
        entry_date date NOT NULL,
        description character varying(500) NOT NULL,
        currency character varying(3) NOT NULL,
        reference_type character varying(64) NOT NULL,
        reference_id character varying(128) NOT NULL,
        reversal_of_journal_entry_id uuid,
        posted_by_user_id uuid NOT NULL,
        posted_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_journal_entries PRIMARY KEY (id),
        CONSTRAINT ak_journal_entries_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE payment_gateway_events (
        id uuid NOT NULL,
        tenant_id uuid,
        provider_name character varying(40) NOT NULL,
        provider_event_id character varying(128) NOT NULL,
        event_type character varying(80) NOT NULL,
        payload_json jsonb NOT NULL,
        received_at_utc timestamptz NOT NULL,
        processed_at_utc timestamptz,
        CONSTRAINT pk_payment_gateway_events PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE payments (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        student_id uuid NOT NULL,
        method character varying(24) NOT NULL,
        currency character varying(3) NOT NULL,
        amount numeric(19,4) NOT NULL,
        idempotency_key character varying(128) NOT NULL,
        provider_name character varying(40),
        provider_reference character varying(128),
        external_reference character varying(128),
        status character varying(32) NOT NULL,
        collector_user_id uuid NOT NULL,
        received_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_payments PRIMARY KEY (id),
        CONSTRAINT ak_payments_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE vendors (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        name character varying(160) NOT NULL,
        contact_email character varying(256),
        tax_identifier character varying(64),
        is_active boolean NOT NULL,
        CONSTRAINT pk_vendors PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE fee_concessions (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        fee_invoice_id uuid NOT NULL,
        concession_type character varying(40) NOT NULL,
        amount numeric(19,4) NOT NULL,
        reason character varying(1000) NOT NULL,
        status character varying(24) NOT NULL,
        requested_by_user_id uuid NOT NULL,
        approved_by_user_id uuid,
        requested_at_utc timestamptz NOT NULL,
        decided_at_utc timestamptz,
        CONSTRAINT pk_fee_concessions PRIMARY KEY (id),
        CONSTRAINT fk_fee_concessions_fee_invoices_tenant_id_fee_invoice_id FOREIGN KEY (tenant_id, fee_invoice_id) REFERENCES fee_invoices (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE fee_invoice_items (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        fee_invoice_id uuid NOT NULL,
        description character varying(200) NOT NULL,
        amount numeric(19,4) NOT NULL,
        CONSTRAINT pk_fee_invoice_items PRIMARY KEY (id),
        CONSTRAINT fk_fee_invoice_items_fee_invoices_tenant_id_fee_invoice_id FOREIGN KEY (tenant_id, fee_invoice_id) REFERENCES fee_invoices (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE fee_structure_items (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        fee_structure_id uuid NOT NULL,
        fee_category_id uuid NOT NULL,
        label character varying(160) NOT NULL,
        amount numeric(19,4) NOT NULL,
        instalment_number integer NOT NULL,
        due_date date,
        CONSTRAINT pk_fee_structure_items PRIMARY KEY (id),
        CONSTRAINT fk_fee_structure_items_fee_categories_tenant_id_fee_category_id FOREIGN KEY (tenant_id, fee_category_id) REFERENCES fee_categories (tenant_id, id) ON DELETE RESTRICT,
        CONSTRAINT fk_fee_structure_items_fee_structures_tenant_id_fee_structure_ FOREIGN KEY (tenant_id, fee_structure_id) REFERENCES fee_structures (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE journal_entry_lines (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        journal_entry_id uuid NOT NULL,
        account_id uuid NOT NULL,
        debit_amount numeric(19,4) NOT NULL,
        credit_amount numeric(19,4) NOT NULL,
        memo character varying(300),
        CONSTRAINT pk_journal_entry_lines PRIMARY KEY (id),
        CONSTRAINT fk_journal_entry_lines_accounts_tenant_id_account_id FOREIGN KEY (tenant_id, account_id) REFERENCES accounts (tenant_id, id) ON DELETE RESTRICT,
        CONSTRAINT fk_journal_entry_lines_journal_entries_tenant_id_journal_entry FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES journal_entries (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE fee_receipts (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        payment_id uuid NOT NULL,
        receipt_number character varying(64) NOT NULL,
        status character varying(24) NOT NULL,
        cancellation_reason character varying(500),
        reissued_from_receipt_id uuid,
        issued_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_fee_receipts PRIMARY KEY (id),
        CONSTRAINT fk_fee_receipts_payments_tenant_id_payment_id FOREIGN KEY (tenant_id, payment_id) REFERENCES payments (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE fee_refunds (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        payment_id uuid NOT NULL,
        fee_invoice_id uuid,
        amount numeric(19,4) NOT NULL,
        currency character varying(3) NOT NULL,
        reason character varying(1000) NOT NULL,
        status character varying(24) NOT NULL,
        requested_by_user_id uuid NOT NULL,
        approved_by_user_id uuid,
        reversal_journal_entry_id uuid,
        provider_refund_reference character varying(128),
        requested_at_utc timestamptz NOT NULL,
        decided_at_utc timestamptz,
        CONSTRAINT pk_fee_refunds PRIMARY KEY (id),
        CONSTRAINT fk_fee_refunds_payments_tenant_id_payment_id FOREIGN KEY (tenant_id, payment_id) REFERENCES payments (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE TABLE payment_allocations (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        payment_id uuid NOT NULL,
        fee_invoice_id uuid NOT NULL,
        allocated_amount numeric(19,4) NOT NULL,
        is_reversal boolean NOT NULL,
        allocated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_payment_allocations PRIMARY KEY (id),
        CONSTRAINT fk_payment_allocations_fee_invoices_tenant_id_fee_invoice_id FOREIGN KEY (tenant_id, fee_invoice_id) REFERENCES fee_invoices (tenant_id, id) ON DELETE RESTRICT,
        CONSTRAINT fk_payment_allocations_payments_tenant_id_payment_id FOREIGN KEY (tenant_id, payment_id) REFERENCES payments (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE UNIQUE INDEX ix_accounts_tenant_id_code ON accounts (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE INDEX ix_expenses_tenant_id_expense_date ON expenses (tenant_id, expense_date);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE UNIQUE INDEX ix_fee_categories_tenant_id_code ON fee_categories (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE INDEX ix_fee_concessions_tenant_id_fee_invoice_id ON fee_concessions (tenant_id, fee_invoice_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE INDEX ix_fee_invoice_items_tenant_id_fee_invoice_id ON fee_invoice_items (tenant_id, fee_invoice_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE UNIQUE INDEX ix_fee_invoices_tenant_id_invoice_number ON fee_invoices (tenant_id, invoice_number);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE INDEX ix_fee_invoices_tenant_id_student_id ON fee_invoices (tenant_id, student_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE INDEX ix_fee_ledger_entries_tenant_id_student_id_occurred_at_utc ON fee_ledger_entries (tenant_id, student_id, occurred_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE INDEX ix_fee_receipts_tenant_id_payment_id ON fee_receipts (tenant_id, payment_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE UNIQUE INDEX ix_fee_receipts_tenant_id_receipt_number ON fee_receipts (tenant_id, receipt_number);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE INDEX ix_fee_refunds_tenant_id_payment_id ON fee_refunds (tenant_id, payment_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE INDEX ix_fee_structure_items_tenant_id_fee_category_id ON fee_structure_items (tenant_id, fee_category_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE INDEX ix_fee_structure_items_tenant_id_fee_structure_id ON fee_structure_items (tenant_id, fee_structure_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE UNIQUE INDEX ix_fee_structures_tenant_id_code ON fee_structures (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE UNIQUE INDEX ix_journal_entries_tenant_id_entry_number ON journal_entries (tenant_id, entry_number);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE INDEX ix_journal_entry_lines_tenant_id_account_id ON journal_entry_lines (tenant_id, account_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE INDEX ix_journal_entry_lines_tenant_id_journal_entry_id ON journal_entry_lines (tenant_id, journal_entry_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE INDEX ix_payment_allocations_tenant_id_fee_invoice_id ON payment_allocations (tenant_id, fee_invoice_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE INDEX ix_payment_allocations_tenant_id_payment_id ON payment_allocations (tenant_id, payment_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE UNIQUE INDEX ix_payment_gateway_events_provider_name_provider_event_id ON payment_gateway_events (provider_name, provider_event_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    CREATE UNIQUE INDEX ix_payments_tenant_id_idempotency_key ON payments (tenant_id, idempotency_key);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.fee_categories ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.fee_categories FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS fee_categories_tenant_isolation ON public.fee_categories;
    CREATE POLICY fee_categories_tenant_isolation ON public.fee_categories
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY fee_categories_tenant_isolation_permissive ON public.fee_categories
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.fee_structures ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.fee_structures FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS fee_structures_tenant_isolation ON public.fee_structures;
    CREATE POLICY fee_structures_tenant_isolation ON public.fee_structures
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY fee_structures_tenant_isolation_permissive ON public.fee_structures
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.fee_structure_items ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.fee_structure_items FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS fee_structure_items_tenant_isolation ON public.fee_structure_items;
    CREATE POLICY fee_structure_items_tenant_isolation ON public.fee_structure_items
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY fee_structure_items_tenant_isolation_permissive ON public.fee_structure_items
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.fee_invoices ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.fee_invoices FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS fee_invoices_tenant_isolation ON public.fee_invoices;
    CREATE POLICY fee_invoices_tenant_isolation ON public.fee_invoices
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY fee_invoices_tenant_isolation_permissive ON public.fee_invoices
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.fee_invoice_items ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.fee_invoice_items FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS fee_invoice_items_tenant_isolation ON public.fee_invoice_items;
    CREATE POLICY fee_invoice_items_tenant_isolation ON public.fee_invoice_items
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY fee_invoice_items_tenant_isolation_permissive ON public.fee_invoice_items
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.fee_concessions ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.fee_concessions FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS fee_concessions_tenant_isolation ON public.fee_concessions;
    CREATE POLICY fee_concessions_tenant_isolation ON public.fee_concessions
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY fee_concessions_tenant_isolation_permissive ON public.fee_concessions
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.payments ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.payments FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS payments_tenant_isolation ON public.payments;
    CREATE POLICY payments_tenant_isolation ON public.payments
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY payments_tenant_isolation_permissive ON public.payments
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.payment_allocations ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.payment_allocations FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS payment_allocations_tenant_isolation ON public.payment_allocations;
    CREATE POLICY payment_allocations_tenant_isolation ON public.payment_allocations
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY payment_allocations_tenant_isolation_permissive ON public.payment_allocations
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.fee_receipts ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.fee_receipts FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS fee_receipts_tenant_isolation ON public.fee_receipts;
    CREATE POLICY fee_receipts_tenant_isolation ON public.fee_receipts
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY fee_receipts_tenant_isolation_permissive ON public.fee_receipts
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.fee_refunds ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.fee_refunds FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS fee_refunds_tenant_isolation ON public.fee_refunds;
    CREATE POLICY fee_refunds_tenant_isolation ON public.fee_refunds
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY fee_refunds_tenant_isolation_permissive ON public.fee_refunds
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.fee_ledger_entries ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.fee_ledger_entries FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS fee_ledger_entries_tenant_isolation ON public.fee_ledger_entries;
    CREATE POLICY fee_ledger_entries_tenant_isolation ON public.fee_ledger_entries
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY fee_ledger_entries_tenant_isolation_permissive ON public.fee_ledger_entries
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.accounts ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.accounts FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS accounts_tenant_isolation ON public.accounts;
    CREATE POLICY accounts_tenant_isolation ON public.accounts
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY accounts_tenant_isolation_permissive ON public.accounts
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.journal_entries ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.journal_entries FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS journal_entries_tenant_isolation ON public.journal_entries;
    CREATE POLICY journal_entries_tenant_isolation ON public.journal_entries
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY journal_entries_tenant_isolation_permissive ON public.journal_entries
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.journal_entry_lines ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.journal_entry_lines FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS journal_entry_lines_tenant_isolation ON public.journal_entry_lines;
    CREATE POLICY journal_entry_lines_tenant_isolation ON public.journal_entry_lines
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY journal_entry_lines_tenant_isolation_permissive ON public.journal_entry_lines
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.vendors ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.vendors FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS vendors_tenant_isolation ON public.vendors;
    CREATE POLICY vendors_tenant_isolation ON public.vendors
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY vendors_tenant_isolation_permissive ON public.vendors
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.expenses ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.expenses FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS expenses_tenant_isolation ON public.expenses;
    CREATE POLICY expenses_tenant_isolation ON public.expenses
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY expenses_tenant_isolation_permissive ON public.expenses
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    ALTER TABLE public.payment_gateway_events ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.payment_gateway_events FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS payment_gateway_events_tenant_or_platform_scope ON public.payment_gateway_events;
    CREATE POLICY payment_gateway_events_tenant_or_platform_scope ON public.payment_gateway_events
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
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    DO $$
    BEGIN
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
            REVOKE UPDATE, DELETE, TRUNCATE ON public.journal_entries FROM educare_app;
            GRANT SELECT, INSERT ON public.journal_entries TO educare_app;
        END IF;
    END
    $$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    DO $$
    BEGIN
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
            REVOKE UPDATE, DELETE, TRUNCATE ON public.journal_entry_lines FROM educare_app;
            GRANT SELECT, INSERT ON public.journal_entry_lines TO educare_app;
        END IF;
    END
    $$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    DO $$
    BEGIN
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
            REVOKE UPDATE, DELETE, TRUNCATE ON public.fee_ledger_entries FROM educare_app;
            GRANT SELECT, INSERT ON public.fee_ledger_entries TO educare_app;
        END IF;
    END
    $$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    DO $$
    BEGIN
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
            REVOKE UPDATE, DELETE, TRUNCATE ON public.payment_allocations FROM educare_app;
            GRANT SELECT, INSERT ON public.payment_allocations TO educare_app;
        END IF;
    END
    $$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_finance WHERE "migration_id" = '20261227224949_InitialFinance') THEN
    INSERT INTO public.__ef_migrations_finance (migration_id, product_version)
    VALUES ('20261227224949_InitialFinance', '10.0.16');
    END IF;
END $EF$;
COMMIT;



-- === Source: payroll_up.sql ===
CREATE TABLE IF NOT EXISTS public.__ef_migrations_payroll (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_payroll PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_payroll WHERE "migration_id" = '20261227224954_InitialPayroll') THEN
    CREATE TABLE payroll_runs (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        year integer NOT NULL,
        month integer NOT NULL,
        currency character varying(3) NOT NULL,
        status character varying(24) NOT NULL,
        prepared_by_user_id uuid NOT NULL,
        approved_by_user_id uuid,
        executed_by_user_id uuid,
        payment_reference character varying(128),
        created_at_utc timestamptz NOT NULL,
        approved_at_utc timestamptz,
        executed_at_utc timestamptz,
        CONSTRAINT pk_payroll_runs PRIMARY KEY (id),
        CONSTRAINT ak_payroll_runs_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_payroll WHERE "migration_id" = '20261227224954_InitialPayroll') THEN
    CREATE TABLE salary_components (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(120) NOT NULL,
        component_type character varying(24) NOT NULL,
        default_amount numeric(19,4) NOT NULL,
        is_active boolean NOT NULL,
        CONSTRAINT pk_salary_components PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_payroll WHERE "migration_id" = '20261227224954_InitialPayroll') THEN
    CREATE TABLE payroll_items (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        payroll_run_id uuid NOT NULL,
        employee_id uuid NOT NULL,
        gross_earnings numeric(19,4) NOT NULL,
        total_deductions numeric(19,4) NOT NULL,
        net_payable numeric(19,4) NOT NULL,
        payslip_reference character varying(64),
        CONSTRAINT pk_payroll_items PRIMARY KEY (id),
        CONSTRAINT fk_payroll_items_payroll_runs_tenant_id_payroll_run_id FOREIGN KEY (tenant_id, payroll_run_id) REFERENCES payroll_runs (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_payroll WHERE "migration_id" = '20261227224954_InitialPayroll') THEN
    CREATE INDEX ix_payroll_items_tenant_id_payroll_run_id ON payroll_items (tenant_id, payroll_run_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_payroll WHERE "migration_id" = '20261227224954_InitialPayroll') THEN
    CREATE UNIQUE INDEX ix_payroll_runs_tenant_id_year_month ON payroll_runs (tenant_id, year, month);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_payroll WHERE "migration_id" = '20261227224954_InitialPayroll') THEN
    CREATE UNIQUE INDEX ix_salary_components_tenant_id_code ON salary_components (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_payroll WHERE "migration_id" = '20261227224954_InitialPayroll') THEN
    ALTER TABLE public.salary_components ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.salary_components FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS salary_components_tenant_isolation ON public.salary_components;
    CREATE POLICY salary_components_tenant_isolation ON public.salary_components
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY salary_components_tenant_isolation_permissive ON public.salary_components
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_payroll WHERE "migration_id" = '20261227224954_InitialPayroll') THEN
    ALTER TABLE public.payroll_runs ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.payroll_runs FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS payroll_runs_tenant_isolation ON public.payroll_runs;
    CREATE POLICY payroll_runs_tenant_isolation ON public.payroll_runs
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY payroll_runs_tenant_isolation_permissive ON public.payroll_runs
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_payroll WHERE "migration_id" = '20261227224954_InitialPayroll') THEN
    ALTER TABLE public.payroll_items ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.payroll_items FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS payroll_items_tenant_isolation ON public.payroll_items;
    CREATE POLICY payroll_items_tenant_isolation ON public.payroll_items
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY payroll_items_tenant_isolation_permissive ON public.payroll_items
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_payroll WHERE "migration_id" = '20261227224954_InitialPayroll') THEN
    INSERT INTO public.__ef_migrations_payroll (migration_id, product_version)
    VALUES ('20261227224954_InitialPayroll', '10.0.16');
    END IF;
END $EF$;
COMMIT;



-- === Source: campus_up.sql ===
CREATE TABLE IF NOT EXISTS public.__ef_migrations_campus (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_campus PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE gate_passes (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        student_id uuid NOT NULL,
        requested_by_user_id uuid NOT NULL,
        authorized_pickup_name character varying(160) NOT NULL,
        reason character varying(500) NOT NULL,
        pass_code character varying(32) NOT NULL,
        status character varying(20) NOT NULL,
        approved_by_user_id uuid,
        issued_at_utc timestamptz NOT NULL,
        used_at_utc timestamptz,
        CONSTRAINT pk_gate_passes PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE hostels (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(160) NOT NULL,
        gender_policy character varying(20) NOT NULL,
        monthly_fee numeric(19,4) NOT NULL,
        CONSTRAINT pk_hostels PRIMARY KEY (id),
        CONSTRAINT ak_hostels_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE inventory_assets (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        asset_code character varying(40) NOT NULL,
        name character varying(160) NOT NULL,
        category character varying(80) NOT NULL,
        quantity_on_hand integer NOT NULL,
        unit_cost numeric(19,4) NOT NULL,
        location character varying(160),
        CONSTRAINT pk_inventory_assets PRIMARY KEY (id),
        CONSTRAINT ak_inventory_assets_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE library_inventory_audits (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        audit_date date NOT NULL,
        total_expected integer NOT NULL,
        total_scanned integer NOT NULL,
        missing_count integer NOT NULL,
        conducted_by_user_id uuid NOT NULL,
        notes character varying(1000),
        CONSTRAINT pk_library_inventory_audits PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE library_items (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        isbn character varying(32),
        title character varying(200) NOT NULL,
        author character varying(160) NOT NULL,
        category character varying(80) NOT NULL,
        daily_fine_rate numeric(19,4) NOT NULL,
        CONSTRAINT pk_library_items PRIMARY KEY (id),
        CONSTRAINT ak_library_items_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE maintenance_tickets (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        inventory_asset_id uuid,
        facility_name character varying(160) NOT NULL,
        issue_summary character varying(1000) NOT NULL,
        priority character varying(20) NOT NULL,
        status character varying(24) NOT NULL,
        estimated_cost numeric(19,4) NOT NULL,
        reported_by_user_id uuid NOT NULL,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_maintenance_tickets PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE transport_routes (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(160) NOT NULL,
        vehicle_id uuid,
        monthly_fee numeric(19,4) NOT NULL,
        CONSTRAINT pk_transport_routes PRIMARY KEY (id),
        CONSTRAINT ak_transport_routes_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE transport_vehicles (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        registration_number character varying(32) NOT NULL,
        capacity integer NOT NULL,
        driver_name character varying(160) NOT NULL,
        driver_phone character varying(32) NOT NULL,
        gps_device_id character varying(64),
        is_active boolean NOT NULL,
        CONSTRAINT pk_transport_vehicles PRIMARY KEY (id),
        CONSTRAINT ak_transport_vehicles_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE visitor_logs (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        visitor_name character varying(160) NOT NULL,
        phone character varying(32) NOT NULL,
        purpose character varying(300) NOT NULL,
        host_user_id uuid,
        checked_in_at_utc timestamptz NOT NULL,
        checked_out_at_utc timestamptz,
        CONSTRAINT pk_visitor_logs PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE hostel_rooms (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        hostel_id uuid NOT NULL,
        room_number character varying(24) NOT NULL,
        total_beds integer NOT NULL,
        CONSTRAINT pk_hostel_rooms PRIMARY KEY (id),
        CONSTRAINT ak_hostel_rooms_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_hostel_rooms_hostels_tenant_id_hostel_id FOREIGN KEY (tenant_id, hostel_id) REFERENCES hostels (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE library_copies (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        library_item_id uuid NOT NULL,
        barcode character varying(64) NOT NULL,
        status character varying(20) NOT NULL,
        CONSTRAINT pk_library_copies PRIMARY KEY (id),
        CONSTRAINT ak_library_copies_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_library_copies_library_items_tenant_id_library_item_id FOREIGN KEY (tenant_id, library_item_id) REFERENCES library_items (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE transport_stops (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        transport_route_id uuid NOT NULL,
        stop_name character varying(160) NOT NULL,
        sort_order integer NOT NULL,
        pickup_time time without time zone NOT NULL,
        CONSTRAINT pk_transport_stops PRIMARY KEY (id),
        CONSTRAINT ak_transport_stops_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_transport_stops_transport_routes_tenant_id_transport_route_ FOREIGN KEY (tenant_id, transport_route_id) REFERENCES transport_routes (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE hostel_beds (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        hostel_room_id uuid NOT NULL,
        bed_label character varying(24) NOT NULL,
        status character varying(20) NOT NULL,
        CONSTRAINT pk_hostel_beds PRIMARY KEY (id),
        CONSTRAINT ak_hostel_beds_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_hostel_beds_hostel_rooms_tenant_id_hostel_room_id FOREIGN KEY (tenant_id, hostel_room_id) REFERENCES hostel_rooms (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE library_loans (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        library_copy_id uuid NOT NULL,
        borrower_user_id uuid NOT NULL,
        issued_at_utc timestamptz NOT NULL,
        due_at_utc timestamptz NOT NULL,
        returned_at_utc timestamptz,
        renewal_count integer NOT NULL,
        fine_amount numeric(19,4) NOT NULL,
        fine_status character varying(20) NOT NULL,
        CONSTRAINT pk_library_loans PRIMARY KEY (id),
        CONSTRAINT fk_library_loans_library_copies_tenant_id_library_copy_id FOREIGN KEY (tenant_id, library_copy_id) REFERENCES library_copies (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE transport_assignments (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        student_id uuid NOT NULL,
        transport_route_id uuid NOT NULL,
        transport_stop_id uuid NOT NULL,
        status character varying(20) NOT NULL,
        assigned_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_transport_assignments PRIMARY KEY (id),
        CONSTRAINT fk_transport_assignments_transport_routes_tenant_id_transport_ FOREIGN KEY (tenant_id, transport_route_id) REFERENCES transport_routes (tenant_id, id) ON DELETE RESTRICT,
        CONSTRAINT fk_transport_assignments_transport_stops_tenant_id_transport_s FOREIGN KEY (tenant_id, transport_stop_id) REFERENCES transport_stops (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE TABLE hostel_allocations (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        student_id uuid NOT NULL,
        hostel_bed_id uuid NOT NULL,
        mess_plan character varying(24) NOT NULL,
        monthly_mess_fee numeric(19,4) NOT NULL,
        allocated_at_utc timestamptz NOT NULL,
        vacated_at_utc timestamptz,
        CONSTRAINT pk_hostel_allocations PRIMARY KEY (id),
        CONSTRAINT fk_hostel_allocations_hostel_beds_tenant_id_hostel_bed_id FOREIGN KEY (tenant_id, hostel_bed_id) REFERENCES hostel_beds (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE UNIQUE INDEX ix_gate_passes_tenant_id_pass_code ON gate_passes (tenant_id, pass_code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE INDEX ix_hostel_allocations_tenant_id_hostel_bed_id ON hostel_allocations (tenant_id, hostel_bed_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE UNIQUE INDEX ix_hostel_beds_tenant_id_hostel_room_id_bed_label ON hostel_beds (tenant_id, hostel_room_id, bed_label);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE UNIQUE INDEX ix_hostel_rooms_tenant_id_hostel_id_room_number ON hostel_rooms (tenant_id, hostel_id, room_number);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE UNIQUE INDEX ix_hostels_tenant_id_code ON hostels (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE UNIQUE INDEX ix_inventory_assets_tenant_id_asset_code ON inventory_assets (tenant_id, asset_code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE UNIQUE INDEX ix_library_copies_tenant_id_barcode ON library_copies (tenant_id, barcode);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE INDEX ix_library_copies_tenant_id_library_item_id ON library_copies (tenant_id, library_item_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE INDEX ix_library_loans_tenant_id_library_copy_id ON library_loans (tenant_id, library_copy_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE INDEX ix_transport_assignments_tenant_id_transport_route_id ON transport_assignments (tenant_id, transport_route_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE INDEX ix_transport_assignments_tenant_id_transport_stop_id ON transport_assignments (tenant_id, transport_stop_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE UNIQUE INDEX ix_transport_routes_tenant_id_code ON transport_routes (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE INDEX ix_transport_stops_tenant_id_transport_route_id ON transport_stops (tenant_id, transport_route_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE UNIQUE INDEX ix_transport_vehicles_tenant_id_registration_number ON transport_vehicles (tenant_id, registration_number);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    CREATE INDEX ix_visitor_logs_tenant_id_checked_in_at_utc ON visitor_logs (tenant_id, checked_in_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.gate_passes ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.gate_passes FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS gate_passes_tenant_isolation ON public.gate_passes;
    CREATE POLICY gate_passes_tenant_isolation ON public.gate_passes
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY gate_passes_tenant_isolation_permissive ON public.gate_passes
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.hostels ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.hostels FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS hostels_tenant_isolation ON public.hostels;
    CREATE POLICY hostels_tenant_isolation ON public.hostels
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY hostels_tenant_isolation_permissive ON public.hostels
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.hostel_allocations ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.hostel_allocations FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS hostel_allocations_tenant_isolation ON public.hostel_allocations;
    CREATE POLICY hostel_allocations_tenant_isolation ON public.hostel_allocations
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY hostel_allocations_tenant_isolation_permissive ON public.hostel_allocations
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.hostel_beds ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.hostel_beds FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS hostel_beds_tenant_isolation ON public.hostel_beds;
    CREATE POLICY hostel_beds_tenant_isolation ON public.hostel_beds
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY hostel_beds_tenant_isolation_permissive ON public.hostel_beds
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.hostel_rooms ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.hostel_rooms FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS hostel_rooms_tenant_isolation ON public.hostel_rooms;
    CREATE POLICY hostel_rooms_tenant_isolation ON public.hostel_rooms
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY hostel_rooms_tenant_isolation_permissive ON public.hostel_rooms
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.inventory_assets ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.inventory_assets FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS inventory_assets_tenant_isolation ON public.inventory_assets;
    CREATE POLICY inventory_assets_tenant_isolation ON public.inventory_assets
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY inventory_assets_tenant_isolation_permissive ON public.inventory_assets
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.library_copies ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.library_copies FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS library_copies_tenant_isolation ON public.library_copies;
    CREATE POLICY library_copies_tenant_isolation ON public.library_copies
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY library_copies_tenant_isolation_permissive ON public.library_copies
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.library_inventory_audits ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.library_inventory_audits FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS library_inventory_audits_tenant_isolation ON public.library_inventory_audits;
    CREATE POLICY library_inventory_audits_tenant_isolation ON public.library_inventory_audits
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY library_inventory_audits_tenant_isolation_permissive ON public.library_inventory_audits
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.library_items ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.library_items FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS library_items_tenant_isolation ON public.library_items;
    CREATE POLICY library_items_tenant_isolation ON public.library_items
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY library_items_tenant_isolation_permissive ON public.library_items
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.library_loans ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.library_loans FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS library_loans_tenant_isolation ON public.library_loans;
    CREATE POLICY library_loans_tenant_isolation ON public.library_loans
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY library_loans_tenant_isolation_permissive ON public.library_loans
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.maintenance_tickets ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.maintenance_tickets FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS maintenance_tickets_tenant_isolation ON public.maintenance_tickets;
    CREATE POLICY maintenance_tickets_tenant_isolation ON public.maintenance_tickets
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY maintenance_tickets_tenant_isolation_permissive ON public.maintenance_tickets
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.transport_assignments ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.transport_assignments FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS transport_assignments_tenant_isolation ON public.transport_assignments;
    CREATE POLICY transport_assignments_tenant_isolation ON public.transport_assignments
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY transport_assignments_tenant_isolation_permissive ON public.transport_assignments
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.transport_routes ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.transport_routes FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS transport_routes_tenant_isolation ON public.transport_routes;
    CREATE POLICY transport_routes_tenant_isolation ON public.transport_routes
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY transport_routes_tenant_isolation_permissive ON public.transport_routes
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.transport_stops ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.transport_stops FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS transport_stops_tenant_isolation ON public.transport_stops;
    CREATE POLICY transport_stops_tenant_isolation ON public.transport_stops
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY transport_stops_tenant_isolation_permissive ON public.transport_stops
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.transport_vehicles ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.transport_vehicles FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS transport_vehicles_tenant_isolation ON public.transport_vehicles;
    CREATE POLICY transport_vehicles_tenant_isolation ON public.transport_vehicles
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY transport_vehicles_tenant_isolation_permissive ON public.transport_vehicles
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    ALTER TABLE public.visitor_logs ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.visitor_logs FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS visitor_logs_tenant_isolation ON public.visitor_logs;
    CREATE POLICY visitor_logs_tenant_isolation ON public.visitor_logs
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY visitor_logs_tenant_isolation_permissive ON public.visitor_logs
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_campus WHERE "migration_id" = '20261227220424_InitialCampus') THEN
    INSERT INTO public.__ef_migrations_campus (migration_id, product_version)
    VALUES ('20261227220424_InitialCampus', '10.0.16');
    END IF;
END $EF$;
COMMIT;


