-- V029: PayrollService Enhancements (Synced with EF Core Migration 20261231035018_PayrollServiceEnhancements)

BEGIN;

ALTER TABLE public.salary_components
    ADD COLUMN IF NOT EXISTS calculation_type varchar(24) NOT NULL DEFAULT 'Fixed',
    ADD COLUMN IF NOT EXISTS formula_expression varchar(400) NULL,
    ADD COLUMN IF NOT EXISTS is_taxable boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS eligible_for_lop boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;

DO $$ BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ak_salary_components_tenant_id') THEN
        ALTER TABLE public.salary_components ADD CONSTRAINT ak_salary_components_tenant_id UNIQUE (tenant_id, id);
    END IF;
END $$;

ALTER TABLE public.payroll_runs
    ADD COLUMN IF NOT EXISTS branch_id uuid NULL,
    ADD COLUMN IF NOT EXISTS run_code varchar(48) NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS monthly_divisor numeric(19,4) NULL,
    ADD COLUMN IF NOT EXISTS overtime_hourly_rate numeric(19,4) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS total_gross numeric(19,4) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS total_deductions numeric(19,4) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS total_employer_contributions numeric(19,4) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS total_net_pay numeric(19,4) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS decision_notes varchar(1000) NULL,
    ADD COLUMN IF NOT EXISTS submitted_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;

DROP INDEX IF EXISTS public.ix_payroll_runs_tenant_id_year_month;
CREATE INDEX IF NOT EXISTS ix_payroll_runs_tenant_id_year_month ON public.payroll_runs (tenant_id, year, month);
CREATE UNIQUE INDEX IF NOT EXISTS ux_payroll_runs_tenant_branch_period_active
    ON public.payroll_runs (tenant_id, COALESCE(branch_id, '00000000-0000-0000-0000-000000000000'::uuid), year, month)
    WHERE status <> 'Rejected';

ALTER TABLE public.payroll_items
    ADD COLUMN IF NOT EXISTS employee_code varchar(40) NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS employee_name varchar(160) NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS department_name varchar(120) NULL,
    ADD COLUMN IF NOT EXISTS designation_name varchar(120) NULL,
    ADD COLUMN IF NOT EXISTS payable_days numeric(19,4) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS lop_days numeric(19,4) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS overtime_hours numeric(19,4) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS employer_contributions numeric(19,4) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS adjustment_earnings numeric(19,4) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS adjustment_deductions numeric(19,4) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS is_payment_on_hold boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS hold_reason varchar(400) NULL,
    ADD COLUMN IF NOT EXISTS bank_account_last4 varchar(4) NULL,
    ADD COLUMN IF NOT EXISTS snapshot_json jsonb NULL,
    ADD COLUMN IF NOT EXISTS payslip_object_key varchar(500) NULL;

DROP INDEX IF EXISTS public.ix_payroll_items_tenant_id_payroll_run_id;
CREATE UNIQUE INDEX IF NOT EXISTS ix_payroll_items_tenant_id_payroll_run_id_employee_id
    ON public.payroll_items (tenant_id, payroll_run_id, employee_id);

CREATE TABLE IF NOT EXISTS public.salary_structures (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    code varchar(40) NOT NULL,
    name varchar(160) NOT NULL,
    description varchar(500) NULL,
    currency varchar(3) NOT NULL,
    is_active boolean NOT NULL DEFAULT true,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    updated_at_utc timestamptz NULL,
    CONSTRAINT ak_salary_structures_tenant_id UNIQUE (tenant_id, id)
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_salary_structures_tenant_id_code ON public.salary_structures (tenant_id, code);

CREATE TABLE IF NOT EXISTS public.salary_structure_items (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    salary_structure_id uuid NOT NULL,
    salary_component_id uuid NOT NULL,
    value numeric(19,4) NOT NULL,
    formula_expression varchar(400) NULL,
    sort_order integer NOT NULL DEFAULT 0,
    CONSTRAINT fk_salary_structure_items_salary_structures_tenant_id_salary_s FOREIGN KEY (tenant_id, salary_structure_id) REFERENCES public.salary_structures (tenant_id, id) ON DELETE CASCADE,
    CONSTRAINT fk_salary_structure_items_salary_components_tenant_id_salary_c FOREIGN KEY (tenant_id, salary_component_id) REFERENCES public.salary_components (tenant_id, id) ON DELETE RESTRICT
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_salary_structure_items_tenant_id_salary_structure_id_salary
    ON public.salary_structure_items (tenant_id, salary_structure_id, salary_component_id);

CREATE TABLE IF NOT EXISTS public.employee_salary_assignments (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    employee_id uuid NOT NULL,
    salary_structure_id uuid NOT NULL,
    gross_monthly_amount numeric(19,4) NOT NULL,
    component_overrides_json jsonb NULL,
    effective_from date NOT NULL,
    effective_to date NULL,
    assigned_by_user_id uuid NOT NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT fk_employee_salary_assignments_salary_structures_tenant_id_sal FOREIGN KEY (tenant_id, salary_structure_id) REFERENCES public.salary_structures (tenant_id, id) ON DELETE RESTRICT
);
CREATE INDEX IF NOT EXISTS ix_employee_salary_assignments_tenant_id_employee_id_effective
    ON public.employee_salary_assignments (tenant_id, employee_id, effective_from);

CREATE TABLE IF NOT EXISTS public.statutory_rule_configs (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    code varchar(40) NOT NULL,
    name varchar(160) NOT NULL,
    jurisdiction varchar(32) NOT NULL,
    contribution_side varchar(24) NOT NULL,
    rate_percent numeric(7,4) NOT NULL,
    wage_ceiling numeric(19,4) NULL,
    threshold_amount numeric(19,4) NULL,
    max_contribution numeric(19,4) NULL,
    effective_from date NOT NULL,
    effective_to date NULL,
    is_active boolean NOT NULL DEFAULT true,
    created_at_utc timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_statutory_rule_configs_tenant_id_code_effective_from
    ON public.statutory_rule_configs (tenant_id, code, effective_from);

CREATE TABLE IF NOT EXISTS public.payroll_run_adjustments (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    payroll_run_id uuid NOT NULL,
    payroll_item_id uuid NOT NULL,
    adjustment_type varchar(32) NOT NULL,
    amount numeric(19,4) NOT NULL,
    reason varchar(500) NOT NULL,
    created_by_user_id uuid NOT NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_payroll_run_adjustments_tenant_id_payroll_run_id_payroll_it
    ON public.payroll_run_adjustments (tenant_id, payroll_run_id, payroll_item_id);

CREATE TABLE IF NOT EXISTS public.payroll_bank_export_logs (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    payroll_run_id uuid NOT NULL,
    exported_by_user_id uuid NOT NULL,
    employee_count integer NOT NULL,
    total_payout numeric(19,4) NOT NULL,
    format varchar(32) NOT NULL,
    storage_object_key varchar(500) NULL,
    correlation_id varchar(128) NULL,
    exported_at_utc timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_payroll_bank_export_logs_tenant_id_payroll_run_id_exported_
    ON public.payroll_bank_export_logs (tenant_id, payroll_run_id, exported_at_utc);

-- FORCE ROW LEVEL SECURITY + grants
DO $$
DECLARE
    tbl text;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['salary_structures', 'salary_structure_items', 'employee_salary_assignments', 'statutory_rule_configs', 'payroll_run_adjustments', 'payroll_bank_export_logs']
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
            IF tbl = 'payroll_bank_export_logs' THEN
                EXECUTE format('REVOKE UPDATE, DELETE, TRUNCATE ON public.%I FROM educare_app', tbl);
                EXECUTE format('GRANT SELECT, INSERT ON public.%I TO educare_app', tbl);
            ELSE
                EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON public.%I TO educare_app', tbl);
            END IF;
        END IF;
    END LOOP;
END $$;

COMMIT;
