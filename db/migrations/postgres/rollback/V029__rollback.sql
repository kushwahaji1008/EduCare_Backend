-- Rollback V029: PayrollService Enhancements

BEGIN;

DROP INDEX IF EXISTS public.ux_payroll_runs_tenant_branch_period_active;

DO $$
DECLARE
    tbl text;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['payroll_bank_export_logs', 'payroll_run_adjustments', 'statutory_rule_configs', 'employee_salary_assignments', 'salary_structure_items', 'salary_structures']
    LOOP
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I', tbl || '_tenant_isolation', tbl);
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I', tbl || '_tenant_isolation_permissive', tbl);
        EXECUTE format('ALTER TABLE IF EXISTS public.%I NO FORCE ROW LEVEL SECURITY', tbl);
        EXECUTE format('ALTER TABLE IF EXISTS public.%I DISABLE ROW LEVEL SECURITY', tbl);
        EXECUTE format('DROP TABLE IF EXISTS public.%I', tbl);
    END LOOP;
END $$;

DROP INDEX IF EXISTS public.ix_payroll_items_tenant_id_payroll_run_id_employee_id;
CREATE INDEX IF NOT EXISTS ix_payroll_items_tenant_id_payroll_run_id ON public.payroll_items (tenant_id, payroll_run_id);
ALTER TABLE public.payroll_items
    DROP COLUMN IF EXISTS employee_code,
    DROP COLUMN IF EXISTS employee_name,
    DROP COLUMN IF EXISTS department_name,
    DROP COLUMN IF EXISTS designation_name,
    DROP COLUMN IF EXISTS payable_days,
    DROP COLUMN IF EXISTS lop_days,
    DROP COLUMN IF EXISTS overtime_hours,
    DROP COLUMN IF EXISTS employer_contributions,
    DROP COLUMN IF EXISTS adjustment_earnings,
    DROP COLUMN IF EXISTS adjustment_deductions,
    DROP COLUMN IF EXISTS is_payment_on_hold,
    DROP COLUMN IF EXISTS hold_reason,
    DROP COLUMN IF EXISTS bank_account_last4,
    DROP COLUMN IF EXISTS snapshot_json,
    DROP COLUMN IF EXISTS payslip_object_key;

DROP INDEX IF EXISTS public.ix_payroll_runs_tenant_id_year_month;
CREATE UNIQUE INDEX IF NOT EXISTS ix_payroll_runs_tenant_id_year_month ON public.payroll_runs (tenant_id, year, month);
ALTER TABLE public.payroll_runs
    DROP COLUMN IF EXISTS branch_id,
    DROP COLUMN IF EXISTS run_code,
    DROP COLUMN IF EXISTS monthly_divisor,
    DROP COLUMN IF EXISTS overtime_hourly_rate,
    DROP COLUMN IF EXISTS total_gross,
    DROP COLUMN IF EXISTS total_deductions,
    DROP COLUMN IF EXISTS total_employer_contributions,
    DROP COLUMN IF EXISTS total_net_pay,
    DROP COLUMN IF EXISTS decision_notes,
    DROP COLUMN IF EXISTS submitted_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc;

ALTER TABLE public.salary_components
    DROP CONSTRAINT IF EXISTS ak_salary_components_tenant_id,
    DROP COLUMN IF EXISTS calculation_type,
    DROP COLUMN IF EXISTS formula_expression,
    DROP COLUMN IF EXISTS is_taxable,
    DROP COLUMN IF EXISTS eligible_for_lop,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc;

COMMIT;
