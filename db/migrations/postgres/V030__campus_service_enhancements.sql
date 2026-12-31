-- V030: CampusService Enhancements (Synced with EF Core Migration 20261231043230_CampusServiceEnhancements)

BEGIN;

ALTER TABLE public.visitor_logs
    ADD COLUMN IF NOT EXISTS host_employee_id uuid NULL,
    ADD COLUMN IF NOT EXISTS id_proof_type varchar(40) NULL,
    ADD COLUMN IF NOT EXISTS pass_number varchar(40) NULL,
    ADD COLUMN IF NOT EXISTS qr_token_hash varchar(128) NULL;
CREATE INDEX IF NOT EXISTS ix_visitor_logs_tenant_id_qr_token_hash
    ON public.visitor_logs (tenant_id, qr_token_hash);

ALTER TABLE public.transport_vehicles
    ADD COLUMN IF NOT EXISTS driver_employee_id uuid NULL,
    ADD COLUMN IF NOT EXISTS vehicle_type varchar(16) NOT NULL DEFAULT 'Bus';

ALTER TABLE public.transport_stops
    ADD COLUMN IF NOT EXISTS drop_time time without time zone NULL,
    ADD COLUMN IF NOT EXISTS latitude numeric(9,6) NULL,
    ADD COLUMN IF NOT EXISTS longitude numeric(9,6) NULL;

ALTER TABLE public.transport_routes
    ADD COLUMN IF NOT EXISTS branch_id uuid NULL,
    ADD COLUMN IF NOT EXISTS is_active boolean NOT NULL DEFAULT true;

ALTER TABLE public.transport_assignments
    ADD COLUMN IF NOT EXISTS effective_from date NULL,
    ADD COLUMN IF NOT EXISTS effective_to date NULL;

ALTER TABLE public.library_loans
    ADD COLUMN IF NOT EXISTS borrower_entity_id uuid NULL,
    ADD COLUMN IF NOT EXISTS borrower_type varchar(20) NOT NULL DEFAULT 'Student';

ALTER TABLE public.library_items
    ADD COLUMN IF NOT EXISTS branch_id uuid NULL,
    ADD COLUMN IF NOT EXISTS edition varchar(64) NULL,
    ADD COLUMN IF NOT EXISTS is_archived boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS publisher varchar(160) NULL,
    ADD COLUMN IF NOT EXISTS rack_location varchar(64) NULL;

ALTER TABLE public.inventory_assets
    ADD COLUMN IF NOT EXISTS assigned_to varchar(160) NULL,
    ADD COLUMN IF NOT EXISTS condition varchar(40) NULL,
    ADD COLUMN IF NOT EXISTS is_fixed_asset boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS maintenance_status varchar(40) NULL,
    ADD COLUMN IF NOT EXISTS purchase_date date NULL,
    ADD COLUMN IF NOT EXISTS reorder_level integer NOT NULL DEFAULT 5,
    ADD COLUMN IF NOT EXISTS unit varchar(24) NOT NULL DEFAULT 'pcs',
    ADD COLUMN IF NOT EXISTS warranty_expires_on date NULL;

DO $$ BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_inventory_assets_qty_non_negative') THEN
        ALTER TABLE public.inventory_assets ADD CONSTRAINT ck_inventory_assets_qty_non_negative CHECK (quantity_on_hand >= 0);
    END IF;
END $$;

ALTER TABLE public.hostels
    ADD COLUMN IF NOT EXISTS is_active boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS warden_employee_id uuid NULL;

ALTER TABLE public.hostel_rooms
    ADD COLUMN IF NOT EXISTS floor integer NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS monthly_fee numeric(19,4) NULL,
    ADD COLUMN IF NOT EXISTS room_type varchar(24) NOT NULL DEFAULT 'Dormitory';

ALTER TABLE public.hostel_allocations
    ADD COLUMN IF NOT EXISTS check_in_date date NULL,
    ADD COLUMN IF NOT EXISTS check_out_date date NULL,
    ADD COLUMN IF NOT EXISTS vacate_reason varchar(400) NULL;

CREATE TABLE IF NOT EXISTS public.library_policies (
    tenant_id uuid PRIMARY KEY,
    standard_loan_days integer NOT NULL,
    max_renewals integer NOT NULL,
    max_books_per_student integer NOT NULL,
    max_books_per_employee integer NOT NULL,
    daily_fine_rate numeric(19,4) NOT NULL,
    max_fine_amount numeric(19,4) NOT NULL,
    grace_period_days integer NOT NULL,
    updated_at_utc timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE IF NOT EXISTS public.gps_device_registrations (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    vehicle_id uuid NOT NULL,
    device_id varchar(64) NOT NULL,
    device_key_hash varchar(128) NOT NULL,
    is_active boolean NOT NULL DEFAULT true,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    revoked_at_utc timestamptz NULL,
    last_ping_at_utc timestamptz NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_gps_device_registrations_tenant_id_device_id
    ON public.gps_device_registrations (tenant_id, device_id);
CREATE INDEX IF NOT EXISTS ix_gps_device_registrations_tenant_id_vehicle_id
    ON public.gps_device_registrations (tenant_id, vehicle_id);

CREATE TABLE IF NOT EXISTS public.mess_facilities (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    branch_id uuid NOT NULL,
    name varchar(160) NOT NULL,
    capacity integer NOT NULL,
    is_active boolean NOT NULL DEFAULT true,
    CONSTRAINT ak_mess_facilities_tenant_id UNIQUE (tenant_id, id)
);

CREATE TABLE IF NOT EXISTS public.mess_meal_plans (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    mess_facility_id uuid NOT NULL,
    name varchar(120) NOT NULL,
    includes_breakfast boolean NOT NULL,
    includes_lunch boolean NOT NULL,
    includes_dinner boolean NOT NULL,
    monthly_fee numeric(19,4) NOT NULL,
    is_active boolean NOT NULL DEFAULT true,
    CONSTRAINT ak_mess_meal_plans_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_mess_meal_plans_mess_facilities_tenant_id_mess_facility_id
        FOREIGN KEY (tenant_id, mess_facility_id) REFERENCES public.mess_facilities (tenant_id, id) ON DELETE RESTRICT
);
CREATE INDEX IF NOT EXISTS ix_mess_meal_plans_tenant_id_mess_facility_id
    ON public.mess_meal_plans (tenant_id, mess_facility_id);

CREATE TABLE IF NOT EXISTS public.mess_subscriptions (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    student_id uuid NOT NULL,
    mess_meal_plan_id uuid NOT NULL,
    start_date date NOT NULL,
    end_date date NULL,
    status varchar(24) NOT NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT fk_mess_subscriptions_mess_meal_plans_tenant_id_mess_meal_plan
        FOREIGN KEY (tenant_id, mess_meal_plan_id) REFERENCES public.mess_meal_plans (tenant_id, id) ON DELETE RESTRICT
);
CREATE INDEX IF NOT EXISTS ix_mess_subscriptions_tenant_id_mess_meal_plan_id
    ON public.mess_subscriptions (tenant_id, mess_meal_plan_id);

CREATE TABLE IF NOT EXISTS public.mess_attendance (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    mess_subscription_id uuid NOT NULL,
    meal_date date NOT NULL,
    meal_type varchar(24) NOT NULL,
    recorded_at_utc timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_mess_attendance_tenant_id_mess_subscription_id_meal_date_me
    ON public.mess_attendance (tenant_id, mess_subscription_id, meal_date, meal_type);

CREATE TABLE IF NOT EXISTS public.inventory_transactions (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    inventory_asset_id uuid NOT NULL,
    transaction_type varchar(24) NOT NULL,
    quantity integer NOT NULL,
    balance_after integer NOT NULL,
    reference_note varchar(400) NOT NULL,
    performed_by_user_id uuid NOT NULL,
    occurred_at_utc timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT fk_inventory_transactions_inventory_assets_tenant_id_inventory
        FOREIGN KEY (tenant_id, inventory_asset_id) REFERENCES public.inventory_assets (tenant_id, id) ON DELETE RESTRICT
);
CREATE INDEX IF NOT EXISTS ix_inventory_transactions_tenant_id_inventory_asset_id_occurre
    ON public.inventory_transactions (tenant_id, inventory_asset_id, occurred_at_utc);

-- FORCE ROW LEVEL SECURITY + append-only inventory ledger grants
DO $$
DECLARE
    tbl text;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['library_policies', 'gps_device_registrations', 'mess_facilities', 'mess_meal_plans', 'mess_subscriptions', 'mess_attendance', 'inventory_transactions']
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
            IF tbl = 'inventory_transactions' THEN
                EXECUTE format('REVOKE UPDATE, DELETE, TRUNCATE ON public.%I FROM educare_app', tbl);
                EXECUTE format('GRANT SELECT, INSERT ON public.%I TO educare_app', tbl);
            ELSE
                EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON public.%I TO educare_app', tbl);
            END IF;
        END IF;
    END LOOP;
END $$;

COMMIT;
