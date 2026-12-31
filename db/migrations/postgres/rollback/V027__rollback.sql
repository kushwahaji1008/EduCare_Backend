-- Rollback V027: FinanceService Enhancements

BEGIN;

DO $$
DECLARE
    tbl text;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['journal_draft_lines', 'journal_drafts', 'student_fee_assignments', 'fee_invoice_fines']
    LOOP
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I', tbl || '_tenant_isolation', tbl);
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I', tbl || '_tenant_isolation_permissive', tbl);
        EXECUTE format('ALTER TABLE IF EXISTS public.%I NO FORCE ROW LEVEL SECURITY', tbl);
        EXECUTE format('ALTER TABLE IF EXISTS public.%I DISABLE ROW LEVEL SECURITY', tbl);
        EXECUTE format('DROP TABLE IF EXISTS public.%I', tbl);
    END LOOP;
END $$;

DROP INDEX IF EXISTS public.ix_expenses_tenant_id_status;
ALTER TABLE public.expenses
    DROP COLUMN IF EXISTS expense_account_id,
    DROP COLUMN IF EXISTS payment_account_id,
    DROP COLUMN IF EXISTS status,
    DROP COLUMN IF EXISTS bill_object_key,
    DROP COLUMN IF EXISTS payment_reference,
    DROP COLUMN IF EXISTS decision_notes,
    DROP COLUMN IF EXISTS approved_by_user_id,
    DROP COLUMN IF EXISTS approved_at_utc,
    DROP COLUMN IF EXISTS paid_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc;

ALTER TABLE public.vendors
    DROP COLUMN IF EXISTS phone,
    DROP COLUMN IF EXISTS address,
    DROP COLUMN IF EXISTS notes,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.accounts
    DROP COLUMN IF EXISTS parent_account_id,
    DROP COLUMN IF EXISTS description,
    DROP COLUMN IF EXISTS is_system,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

DROP INDEX IF EXISTS public.ix_fee_refunds_tenant_id_status;
ALTER TABLE public.fee_refunds
    DROP COLUMN IF EXISTS decision_notes,
    DROP COLUMN IF EXISTS processed_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc;

ALTER TABLE public.fee_receipts
    DROP COLUMN IF EXISTS pdf_object_key;

DROP INDEX IF EXISTS public.ix_payments_tenant_id_provider_order_id;
DROP INDEX IF EXISTS public.ix_payments_tenant_id_branch_id_received_at_utc;
ALTER TABLE public.payments
    DROP COLUMN IF EXISTS provider_order_id,
    DROP COLUMN IF EXISTS receipt_object_key,
    DROP COLUMN IF EXISTS notes,
    DROP COLUMN IF EXISTS updated_at_utc;

DROP INDEX IF EXISTS public.ix_fee_concessions_tenant_id_status;
ALTER TABLE public.fee_concessions
    DROP COLUMN IF EXISTS branch_id,
    DROP COLUMN IF EXISTS decision_notes,
    DROP COLUMN IF EXISTS updated_at_utc;

DROP INDEX IF EXISTS public.ix_fee_invoices_tenant_id_branch_id_due_date;
DROP INDEX IF EXISTS public.ix_fee_invoices_tenant_id_student_id_fee_structure_id_academic;
ALTER TABLE public.fee_invoices
    DROP COLUMN IF EXISTS academic_session_id,
    DROP COLUMN IF EXISTS fee_structure_id,
    DROP COLUMN IF EXISTS instalment_number,
    DROP COLUMN IF EXISTS invoice_pdf_object_key,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.fee_structure_items
    DROP COLUMN IF EXISTS is_optional;

DROP INDEX IF EXISTS public.ix_fee_structures_tenant_id_branch_id_academic_session_id;
ALTER TABLE public.fee_structures
    DROP COLUMN IF EXISTS branch_id,
    DROP COLUMN IF EXISTS academic_session_id,
    DROP COLUMN IF EXISTS scope_type,
    DROP COLUMN IF EXISTS scope_id,
    DROP COLUMN IF EXISTS description,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.fee_categories
    DROP COLUMN IF EXISTS description,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

COMMIT;
