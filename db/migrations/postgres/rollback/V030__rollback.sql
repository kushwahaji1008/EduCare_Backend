-- Rollback V030: CampusService Enhancements

BEGIN;

DO $$
DECLARE
    tbl text;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['inventory_transactions', 'mess_attendance', 'mess_subscriptions', 'mess_meal_plans', 'mess_facilities', 'gps_device_registrations', 'library_policies']
    LOOP
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I', tbl || '_tenant_isolation_permissive', tbl);
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I', tbl || '_tenant_isolation', tbl);
        EXECUTE format('ALTER TABLE public.%I DISABLE ROW LEVEL SECURITY', tbl);
    END LOOP;
END $$;

DROP TABLE IF EXISTS public.inventory_transactions;
DROP TABLE IF EXISTS public.mess_attendance;
DROP TABLE IF EXISTS public.mess_subscriptions;
DROP TABLE IF EXISTS public.mess_meal_plans;
DROP TABLE IF EXISTS public.mess_facilities;
DROP TABLE IF EXISTS public.gps_device_registrations;
DROP TABLE IF EXISTS public.library_policies;

DROP INDEX IF EXISTS public.ix_visitor_logs_tenant_id_qr_token_hash;
ALTER TABLE public.inventory_assets DROP CONSTRAINT IF EXISTS ck_inventory_assets_qty_non_negative;

ALTER TABLE public.hostel_allocations DROP COLUMN IF EXISTS vacate_reason, DROP COLUMN IF EXISTS check_out_date, DROP COLUMN IF EXISTS check_in_date;
ALTER TABLE public.hostel_rooms DROP COLUMN IF EXISTS room_type, DROP COLUMN IF EXISTS monthly_fee, DROP COLUMN IF EXISTS floor;
ALTER TABLE public.hostels DROP COLUMN IF EXISTS warden_employee_id, DROP COLUMN IF EXISTS is_active;
ALTER TABLE public.inventory_assets DROP COLUMN IF EXISTS warranty_expires_on, DROP COLUMN IF EXISTS unit, DROP COLUMN IF EXISTS reorder_level, DROP COLUMN IF EXISTS purchase_date, DROP COLUMN IF EXISTS maintenance_status, DROP COLUMN IF EXISTS is_fixed_asset, DROP COLUMN IF EXISTS condition, DROP COLUMN IF EXISTS assigned_to;
ALTER TABLE public.library_items DROP COLUMN IF EXISTS rack_location, DROP COLUMN IF EXISTS publisher, DROP COLUMN IF EXISTS is_archived, DROP COLUMN IF EXISTS edition, DROP COLUMN IF EXISTS branch_id;
ALTER TABLE public.library_loans DROP COLUMN IF EXISTS borrower_type, DROP COLUMN IF EXISTS borrower_entity_id;
ALTER TABLE public.transport_assignments DROP COLUMN IF EXISTS effective_to, DROP COLUMN IF EXISTS effective_from;
ALTER TABLE public.transport_routes DROP COLUMN IF EXISTS is_active, DROP COLUMN IF EXISTS branch_id;
ALTER TABLE public.transport_stops DROP COLUMN IF EXISTS longitude, DROP COLUMN IF EXISTS latitude, DROP COLUMN IF EXISTS drop_time;
ALTER TABLE public.transport_vehicles DROP COLUMN IF EXISTS vehicle_type, DROP COLUMN IF EXISTS driver_employee_id;
ALTER TABLE public.visitor_logs DROP COLUMN IF EXISTS qr_token_hash, DROP COLUMN IF EXISTS pass_number, DROP COLUMN IF EXISTS id_proof_type, DROP COLUMN IF EXISTS host_employee_id;

COMMIT;
