-- V027: FinanceService Enhancements (Synced with EF Core Migration 20261231032330_FinanceServiceEnhancements)
-- Note: journal_entries, journal_entry_lines, fee_ledger_entries, and payment_allocations remain strictly append-only for educare_app.

BEGIN;

ALTER TABLE public.fee_categories
    ADD COLUMN IF NOT EXISTS description varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

ALTER TABLE public.fee_structures
    ADD COLUMN IF NOT EXISTS branch_id uuid NULL,
    ADD COLUMN IF NOT EXISTS academic_session_id uuid NULL,
    ADD COLUMN IF NOT EXISTS scope_type varchar(24) NULL,
    ADD COLUMN IF NOT EXISTS scope_id uuid NULL,
    ADD COLUMN IF NOT EXISTS description varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

CREATE INDEX IF NOT EXISTS ix_fee_structures_tenant_id_branch_id_academic_session_id
    ON public.fee_structures (tenant_id, branch_id, academic_session_id);

ALTER TABLE public.fee_structure_items
    ADD COLUMN IF NOT EXISTS is_optional boolean NOT NULL DEFAULT false;

ALTER TABLE public.fee_invoices
    ADD COLUMN IF NOT EXISTS academic_session_id uuid NULL,
    ADD COLUMN IF NOT EXISTS fee_structure_id uuid NULL,
    ADD COLUMN IF NOT EXISTS instalment_number integer NULL,
    ADD COLUMN IF NOT EXISTS invoice_pdf_object_key varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

CREATE INDEX IF NOT EXISTS ix_fee_invoices_tenant_id_branch_id_due_date
    ON public.fee_invoices (tenant_id, branch_id, due_date);
CREATE INDEX IF NOT EXISTS ix_fee_invoices_tenant_id_student_id_fee_structure_id_academic
    ON public.fee_invoices (tenant_id, student_id, fee_structure_id, academic_session_id, instalment_number);

ALTER TABLE public.fee_concessions
    ADD COLUMN IF NOT EXISTS branch_id uuid NULL,
    ADD COLUMN IF NOT EXISTS decision_notes varchar(1000) NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;

CREATE INDEX IF NOT EXISTS ix_fee_concessions_tenant_id_status
    ON public.fee_concessions (tenant_id, status);

ALTER TABLE public.payments
    ADD COLUMN IF NOT EXISTS provider_order_id varchar(128) NULL,
    ADD COLUMN IF NOT EXISTS receipt_object_key varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS notes varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;

CREATE INDEX IF NOT EXISTS ix_payments_tenant_id_provider_order_id
    ON public.payments (tenant_id, provider_order_id);
CREATE INDEX IF NOT EXISTS ix_payments_tenant_id_branch_id_received_at_utc
    ON public.payments (tenant_id, branch_id, received_at_utc);

ALTER TABLE public.fee_receipts
    ADD COLUMN IF NOT EXISTS pdf_object_key varchar(500) NULL;

ALTER TABLE public.fee_refunds
    ADD COLUMN IF NOT EXISTS decision_notes varchar(1000) NULL,
    ADD COLUMN IF NOT EXISTS processed_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;

CREATE INDEX IF NOT EXISTS ix_fee_refunds_tenant_id_status
    ON public.fee_refunds (tenant_id, status);

ALTER TABLE public.accounts
    ADD COLUMN IF NOT EXISTS parent_account_id uuid NULL,
    ADD COLUMN IF NOT EXISTS description varchar(400) NULL,
    ADD COLUMN IF NOT EXISTS is_system boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

ALTER TABLE public.vendors
    ADD COLUMN IF NOT EXISTS phone varchar(32) NULL,
    ADD COLUMN IF NOT EXISTS address varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS notes varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

ALTER TABLE public.expenses
    ADD COLUMN IF NOT EXISTS expense_account_id uuid NULL,
    ADD COLUMN IF NOT EXISTS payment_account_id uuid NULL,
    ADD COLUMN IF NOT EXISTS status varchar(24) NOT NULL DEFAULT 'PendingApproval',
    ADD COLUMN IF NOT EXISTS bill_object_key varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS payment_reference varchar(128) NULL,
    ADD COLUMN IF NOT EXISTS decision_notes varchar(1000) NULL,
    ADD COLUMN IF NOT EXISTS approved_by_user_id uuid NULL,
    ADD COLUMN IF NOT EXISTS approved_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS paid_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;

CREATE INDEX IF NOT EXISTS ix_expenses_tenant_id_status
    ON public.expenses (tenant_id, status);

CREATE TABLE IF NOT EXISTS public.fee_invoice_fines (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    fee_invoice_id uuid NOT NULL,
    amount numeric(19,4) NOT NULL CHECK (amount > 0),
    reason varchar(500) NOT NULL,
    is_waived boolean NOT NULL DEFAULT false,
    applied_by_user_id uuid NOT NULL,
    applied_at_utc timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT fk_fee_invoice_fines_fee_invoices_tenant_id_fee_invoice_id
        FOREIGN KEY (tenant_id, fee_invoice_id) REFERENCES public.fee_invoices (tenant_id, id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_fee_invoice_fines_tenant_id_fee_invoice_id
    ON public.fee_invoice_fines (tenant_id, fee_invoice_id);

CREATE TABLE IF NOT EXISTS public.student_fee_assignments (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    student_id uuid NOT NULL,
    fee_structure_id uuid NOT NULL,
    academic_session_id uuid NULL,
    notes varchar(500) NULL,
    is_active boolean NOT NULL DEFAULT true,
    assigned_by_user_id uuid NOT NULL,
    assigned_at_utc timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT fk_student_fee_assignments_fee_structures_tenant_id_fee_struct
        FOREIGN KEY (tenant_id, fee_structure_id) REFERENCES public.fee_structures (tenant_id, id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_student_fee_assignments_tenant_id_student_id_fee_structure_
    ON public.student_fee_assignments (tenant_id, student_id, fee_structure_id, academic_session_id);

CREATE TABLE IF NOT EXISTS public.journal_drafts (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    draft_number varchar(64) NOT NULL,
    entry_date date NOT NULL,
    description varchar(500) NOT NULL,
    currency varchar(3) NOT NULL,
    reference_type varchar(64) NOT NULL,
    reference_id varchar(128) NOT NULL,
    status varchar(24) NOT NULL,
    posted_journal_entry_id uuid NULL,
    created_by_user_id uuid NOT NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    updated_at_utc timestamptz NULL,
    CONSTRAINT ak_journal_drafts_tenant_id UNIQUE (tenant_id, id)
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_journal_drafts_tenant_id_draft_number
    ON public.journal_drafts (tenant_id, draft_number);
CREATE INDEX IF NOT EXISTS ix_journal_drafts_tenant_id_status
    ON public.journal_drafts (tenant_id, status);

CREATE TABLE IF NOT EXISTS public.journal_draft_lines (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    journal_draft_id uuid NOT NULL,
    account_id uuid NOT NULL,
    debit_amount numeric(19,4) NOT NULL,
    credit_amount numeric(19,4) NOT NULL,
    memo varchar(300) NULL,
    CONSTRAINT ck_journal_draft_lines_non_negative CHECK (debit_amount >= 0 AND credit_amount >= 0),
    CONSTRAINT fk_journal_draft_lines_journal_drafts_tenant_id_journal_draft_
        FOREIGN KEY (tenant_id, journal_draft_id) REFERENCES public.journal_drafts (tenant_id, id) ON DELETE CASCADE,
    CONSTRAINT fk_journal_draft_lines_accounts_tenant_id_account_id
        FOREIGN KEY (tenant_id, account_id) REFERENCES public.accounts (tenant_id, id) ON DELETE RESTRICT
);

CREATE INDEX IF NOT EXISTS ix_journal_draft_lines_tenant_id_journal_draft_id
    ON public.journal_draft_lines (tenant_id, journal_draft_id);
CREATE INDEX IF NOT EXISTS ix_journal_draft_lines_tenant_id_account_id
    ON public.journal_draft_lines (tenant_id, account_id);

-- FORCE ROW LEVEL SECURITY + app role grants
DO $$
DECLARE
    tbl text;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['fee_invoice_fines', 'student_fee_assignments', 'journal_drafts', 'journal_draft_lines']
    LOOP
        EXECUTE format('ALTER TABLE public.%I ENABLE ROW LEVEL SECURITY', tbl);
        EXECUTE format('ALTER TABLE public.%I FORCE ROW LEVEL SECURITY', tbl);
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I', tbl || '_tenant_isolation', tbl);
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I', tbl || '_tenant_isolation_permissive', tbl);
        EXECUTE format(
            'CREATE POLICY %I ON public.%I AS RESTRICTIVE FOR ALL USING (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid)',
            tbl || '_tenant_isolation', tbl);
        EXECUTE format(
            'CREATE POLICY %I ON public.%I AS PERMISSIVE FOR ALL USING (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid)',
            tbl || '_tenant_isolation_permissive', tbl);
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
            EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON public.%I TO educare_app', tbl);
        END IF;
    END LOOP;
END $$;

COMMIT;
