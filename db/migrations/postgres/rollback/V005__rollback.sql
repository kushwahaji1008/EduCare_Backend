-- Rollback V005: Reverts CampusDbContext + PayrollDbContext + FinanceDbContext


-- === Source: campus_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS gate_passes_tenant_isolation ON public.gate_passes;
DROP POLICY IF EXISTS gate_passes_tenant_isolation_permissive ON public.gate_passes;
DROP POLICY IF EXISTS gate_passes_tenant_or_platform_scope ON public.gate_passes;
DROP POLICY IF EXISTS gate_passes_self_or_platform ON public.gate_passes;
DROP POLICY IF EXISTS gate_passes_tenant_or_self ON public.gate_passes;
DROP POLICY IF EXISTS gate_passes_read_scope ON public.gate_passes;
DROP POLICY IF EXISTS gate_passes_write_scope ON public.gate_passes;
ALTER TABLE public.gate_passes NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.gate_passes DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS hostels_tenant_isolation ON public.hostels;
DROP POLICY IF EXISTS hostels_tenant_isolation_permissive ON public.hostels;
DROP POLICY IF EXISTS hostels_tenant_or_platform_scope ON public.hostels;
DROP POLICY IF EXISTS hostels_self_or_platform ON public.hostels;
DROP POLICY IF EXISTS hostels_tenant_or_self ON public.hostels;
DROP POLICY IF EXISTS hostels_read_scope ON public.hostels;
DROP POLICY IF EXISTS hostels_write_scope ON public.hostels;
ALTER TABLE public.hostels NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.hostels DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS hostel_allocations_tenant_isolation ON public.hostel_allocations;
DROP POLICY IF EXISTS hostel_allocations_tenant_isolation_permissive ON public.hostel_allocations;
DROP POLICY IF EXISTS hostel_allocations_tenant_or_platform_scope ON public.hostel_allocations;
DROP POLICY IF EXISTS hostel_allocations_self_or_platform ON public.hostel_allocations;
DROP POLICY IF EXISTS hostel_allocations_tenant_or_self ON public.hostel_allocations;
DROP POLICY IF EXISTS hostel_allocations_read_scope ON public.hostel_allocations;
DROP POLICY IF EXISTS hostel_allocations_write_scope ON public.hostel_allocations;
ALTER TABLE public.hostel_allocations NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.hostel_allocations DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS hostel_beds_tenant_isolation ON public.hostel_beds;
DROP POLICY IF EXISTS hostel_beds_tenant_isolation_permissive ON public.hostel_beds;
DROP POLICY IF EXISTS hostel_beds_tenant_or_platform_scope ON public.hostel_beds;
DROP POLICY IF EXISTS hostel_beds_self_or_platform ON public.hostel_beds;
DROP POLICY IF EXISTS hostel_beds_tenant_or_self ON public.hostel_beds;
DROP POLICY IF EXISTS hostel_beds_read_scope ON public.hostel_beds;
DROP POLICY IF EXISTS hostel_beds_write_scope ON public.hostel_beds;
ALTER TABLE public.hostel_beds NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.hostel_beds DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS hostel_rooms_tenant_isolation ON public.hostel_rooms;
DROP POLICY IF EXISTS hostel_rooms_tenant_isolation_permissive ON public.hostel_rooms;
DROP POLICY IF EXISTS hostel_rooms_tenant_or_platform_scope ON public.hostel_rooms;
DROP POLICY IF EXISTS hostel_rooms_self_or_platform ON public.hostel_rooms;
DROP POLICY IF EXISTS hostel_rooms_tenant_or_self ON public.hostel_rooms;
DROP POLICY IF EXISTS hostel_rooms_read_scope ON public.hostel_rooms;
DROP POLICY IF EXISTS hostel_rooms_write_scope ON public.hostel_rooms;
ALTER TABLE public.hostel_rooms NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.hostel_rooms DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS inventory_assets_tenant_isolation ON public.inventory_assets;
DROP POLICY IF EXISTS inventory_assets_tenant_isolation_permissive ON public.inventory_assets;
DROP POLICY IF EXISTS inventory_assets_tenant_or_platform_scope ON public.inventory_assets;
DROP POLICY IF EXISTS inventory_assets_self_or_platform ON public.inventory_assets;
DROP POLICY IF EXISTS inventory_assets_tenant_or_self ON public.inventory_assets;
DROP POLICY IF EXISTS inventory_assets_read_scope ON public.inventory_assets;
DROP POLICY IF EXISTS inventory_assets_write_scope ON public.inventory_assets;
ALTER TABLE public.inventory_assets NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.inventory_assets DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS library_copies_tenant_isolation ON public.library_copies;
DROP POLICY IF EXISTS library_copies_tenant_isolation_permissive ON public.library_copies;
DROP POLICY IF EXISTS library_copies_tenant_or_platform_scope ON public.library_copies;
DROP POLICY IF EXISTS library_copies_self_or_platform ON public.library_copies;
DROP POLICY IF EXISTS library_copies_tenant_or_self ON public.library_copies;
DROP POLICY IF EXISTS library_copies_read_scope ON public.library_copies;
DROP POLICY IF EXISTS library_copies_write_scope ON public.library_copies;
ALTER TABLE public.library_copies NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.library_copies DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS library_inventory_audits_tenant_isolation ON public.library_inventory_audits;
DROP POLICY IF EXISTS library_inventory_audits_tenant_isolation_permissive ON public.library_inventory_audits;
DROP POLICY IF EXISTS library_inventory_audits_tenant_or_platform_scope ON public.library_inventory_audits;
DROP POLICY IF EXISTS library_inventory_audits_self_or_platform ON public.library_inventory_audits;
DROP POLICY IF EXISTS library_inventory_audits_tenant_or_self ON public.library_inventory_audits;
DROP POLICY IF EXISTS library_inventory_audits_read_scope ON public.library_inventory_audits;
DROP POLICY IF EXISTS library_inventory_audits_write_scope ON public.library_inventory_audits;
ALTER TABLE public.library_inventory_audits NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.library_inventory_audits DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS library_items_tenant_isolation ON public.library_items;
DROP POLICY IF EXISTS library_items_tenant_isolation_permissive ON public.library_items;
DROP POLICY IF EXISTS library_items_tenant_or_platform_scope ON public.library_items;
DROP POLICY IF EXISTS library_items_self_or_platform ON public.library_items;
DROP POLICY IF EXISTS library_items_tenant_or_self ON public.library_items;
DROP POLICY IF EXISTS library_items_read_scope ON public.library_items;
DROP POLICY IF EXISTS library_items_write_scope ON public.library_items;
ALTER TABLE public.library_items NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.library_items DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS library_loans_tenant_isolation ON public.library_loans;
DROP POLICY IF EXISTS library_loans_tenant_isolation_permissive ON public.library_loans;
DROP POLICY IF EXISTS library_loans_tenant_or_platform_scope ON public.library_loans;
DROP POLICY IF EXISTS library_loans_self_or_platform ON public.library_loans;
DROP POLICY IF EXISTS library_loans_tenant_or_self ON public.library_loans;
DROP POLICY IF EXISTS library_loans_read_scope ON public.library_loans;
DROP POLICY IF EXISTS library_loans_write_scope ON public.library_loans;
ALTER TABLE public.library_loans NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.library_loans DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS maintenance_tickets_tenant_isolation ON public.maintenance_tickets;
DROP POLICY IF EXISTS maintenance_tickets_tenant_isolation_permissive ON public.maintenance_tickets;
DROP POLICY IF EXISTS maintenance_tickets_tenant_or_platform_scope ON public.maintenance_tickets;
DROP POLICY IF EXISTS maintenance_tickets_self_or_platform ON public.maintenance_tickets;
DROP POLICY IF EXISTS maintenance_tickets_tenant_or_self ON public.maintenance_tickets;
DROP POLICY IF EXISTS maintenance_tickets_read_scope ON public.maintenance_tickets;
DROP POLICY IF EXISTS maintenance_tickets_write_scope ON public.maintenance_tickets;
ALTER TABLE public.maintenance_tickets NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.maintenance_tickets DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS transport_assignments_tenant_isolation ON public.transport_assignments;
DROP POLICY IF EXISTS transport_assignments_tenant_isolation_permissive ON public.transport_assignments;
DROP POLICY IF EXISTS transport_assignments_tenant_or_platform_scope ON public.transport_assignments;
DROP POLICY IF EXISTS transport_assignments_self_or_platform ON public.transport_assignments;
DROP POLICY IF EXISTS transport_assignments_tenant_or_self ON public.transport_assignments;
DROP POLICY IF EXISTS transport_assignments_read_scope ON public.transport_assignments;
DROP POLICY IF EXISTS transport_assignments_write_scope ON public.transport_assignments;
ALTER TABLE public.transport_assignments NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.transport_assignments DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS transport_routes_tenant_isolation ON public.transport_routes;
DROP POLICY IF EXISTS transport_routes_tenant_isolation_permissive ON public.transport_routes;
DROP POLICY IF EXISTS transport_routes_tenant_or_platform_scope ON public.transport_routes;
DROP POLICY IF EXISTS transport_routes_self_or_platform ON public.transport_routes;
DROP POLICY IF EXISTS transport_routes_tenant_or_self ON public.transport_routes;
DROP POLICY IF EXISTS transport_routes_read_scope ON public.transport_routes;
DROP POLICY IF EXISTS transport_routes_write_scope ON public.transport_routes;
ALTER TABLE public.transport_routes NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.transport_routes DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS transport_stops_tenant_isolation ON public.transport_stops;
DROP POLICY IF EXISTS transport_stops_tenant_isolation_permissive ON public.transport_stops;
DROP POLICY IF EXISTS transport_stops_tenant_or_platform_scope ON public.transport_stops;
DROP POLICY IF EXISTS transport_stops_self_or_platform ON public.transport_stops;
DROP POLICY IF EXISTS transport_stops_tenant_or_self ON public.transport_stops;
DROP POLICY IF EXISTS transport_stops_read_scope ON public.transport_stops;
DROP POLICY IF EXISTS transport_stops_write_scope ON public.transport_stops;
ALTER TABLE public.transport_stops NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.transport_stops DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS transport_vehicles_tenant_isolation ON public.transport_vehicles;
DROP POLICY IF EXISTS transport_vehicles_tenant_isolation_permissive ON public.transport_vehicles;
DROP POLICY IF EXISTS transport_vehicles_tenant_or_platform_scope ON public.transport_vehicles;
DROP POLICY IF EXISTS transport_vehicles_self_or_platform ON public.transport_vehicles;
DROP POLICY IF EXISTS transport_vehicles_tenant_or_self ON public.transport_vehicles;
DROP POLICY IF EXISTS transport_vehicles_read_scope ON public.transport_vehicles;
DROP POLICY IF EXISTS transport_vehicles_write_scope ON public.transport_vehicles;
ALTER TABLE public.transport_vehicles NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.transport_vehicles DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS visitor_logs_tenant_isolation ON public.visitor_logs;
DROP POLICY IF EXISTS visitor_logs_tenant_isolation_permissive ON public.visitor_logs;
DROP POLICY IF EXISTS visitor_logs_tenant_or_platform_scope ON public.visitor_logs;
DROP POLICY IF EXISTS visitor_logs_self_or_platform ON public.visitor_logs;
DROP POLICY IF EXISTS visitor_logs_tenant_or_self ON public.visitor_logs;
DROP POLICY IF EXISTS visitor_logs_read_scope ON public.visitor_logs;
DROP POLICY IF EXISTS visitor_logs_write_scope ON public.visitor_logs;
ALTER TABLE public.visitor_logs NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.visitor_logs DISABLE ROW LEVEL SECURITY;

DROP TABLE gate_passes;

DROP TABLE hostel_allocations;

DROP TABLE inventory_assets;

DROP TABLE library_inventory_audits;

DROP TABLE library_loans;

DROP TABLE maintenance_tickets;

DROP TABLE transport_assignments;

DROP TABLE transport_vehicles;

DROP TABLE visitor_logs;

DROP TABLE hostel_beds;

DROP TABLE library_copies;

DROP TABLE transport_stops;

DROP TABLE hostel_rooms;

DROP TABLE library_items;

DROP TABLE transport_routes;

DROP TABLE hostels;

DELETE FROM public.__ef_migrations_campus
WHERE migration_id = '20261227220424_InitialCampus';

COMMIT;



-- === Source: payroll_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS salary_components_tenant_isolation ON public.salary_components;
DROP POLICY IF EXISTS salary_components_tenant_isolation_permissive ON public.salary_components;
DROP POLICY IF EXISTS salary_components_tenant_or_platform_scope ON public.salary_components;
DROP POLICY IF EXISTS salary_components_self_or_platform ON public.salary_components;
DROP POLICY IF EXISTS salary_components_tenant_or_self ON public.salary_components;
DROP POLICY IF EXISTS salary_components_read_scope ON public.salary_components;
DROP POLICY IF EXISTS salary_components_write_scope ON public.salary_components;
ALTER TABLE public.salary_components NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.salary_components DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS payroll_runs_tenant_isolation ON public.payroll_runs;
DROP POLICY IF EXISTS payroll_runs_tenant_isolation_permissive ON public.payroll_runs;
DROP POLICY IF EXISTS payroll_runs_tenant_or_platform_scope ON public.payroll_runs;
DROP POLICY IF EXISTS payroll_runs_self_or_platform ON public.payroll_runs;
DROP POLICY IF EXISTS payroll_runs_tenant_or_self ON public.payroll_runs;
DROP POLICY IF EXISTS payroll_runs_read_scope ON public.payroll_runs;
DROP POLICY IF EXISTS payroll_runs_write_scope ON public.payroll_runs;
ALTER TABLE public.payroll_runs NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.payroll_runs DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS payroll_items_tenant_isolation ON public.payroll_items;
DROP POLICY IF EXISTS payroll_items_tenant_isolation_permissive ON public.payroll_items;
DROP POLICY IF EXISTS payroll_items_tenant_or_platform_scope ON public.payroll_items;
DROP POLICY IF EXISTS payroll_items_self_or_platform ON public.payroll_items;
DROP POLICY IF EXISTS payroll_items_tenant_or_self ON public.payroll_items;
DROP POLICY IF EXISTS payroll_items_read_scope ON public.payroll_items;
DROP POLICY IF EXISTS payroll_items_write_scope ON public.payroll_items;
ALTER TABLE public.payroll_items NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.payroll_items DISABLE ROW LEVEL SECURITY;

DROP TABLE payroll_items;

DROP TABLE salary_components;

DROP TABLE payroll_runs;

DELETE FROM public.__ef_migrations_payroll
WHERE migration_id = '20261227224954_InitialPayroll';

COMMIT;



-- === Source: finance_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS fee_categories_tenant_isolation ON public.fee_categories;
DROP POLICY IF EXISTS fee_categories_tenant_isolation_permissive ON public.fee_categories;
DROP POLICY IF EXISTS fee_categories_tenant_or_platform_scope ON public.fee_categories;
DROP POLICY IF EXISTS fee_categories_self_or_platform ON public.fee_categories;
DROP POLICY IF EXISTS fee_categories_tenant_or_self ON public.fee_categories;
DROP POLICY IF EXISTS fee_categories_read_scope ON public.fee_categories;
DROP POLICY IF EXISTS fee_categories_write_scope ON public.fee_categories;
ALTER TABLE public.fee_categories NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.fee_categories DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS fee_structures_tenant_isolation ON public.fee_structures;
DROP POLICY IF EXISTS fee_structures_tenant_isolation_permissive ON public.fee_structures;
DROP POLICY IF EXISTS fee_structures_tenant_or_platform_scope ON public.fee_structures;
DROP POLICY IF EXISTS fee_structures_self_or_platform ON public.fee_structures;
DROP POLICY IF EXISTS fee_structures_tenant_or_self ON public.fee_structures;
DROP POLICY IF EXISTS fee_structures_read_scope ON public.fee_structures;
DROP POLICY IF EXISTS fee_structures_write_scope ON public.fee_structures;
ALTER TABLE public.fee_structures NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.fee_structures DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS fee_structure_items_tenant_isolation ON public.fee_structure_items;
DROP POLICY IF EXISTS fee_structure_items_tenant_isolation_permissive ON public.fee_structure_items;
DROP POLICY IF EXISTS fee_structure_items_tenant_or_platform_scope ON public.fee_structure_items;
DROP POLICY IF EXISTS fee_structure_items_self_or_platform ON public.fee_structure_items;
DROP POLICY IF EXISTS fee_structure_items_tenant_or_self ON public.fee_structure_items;
DROP POLICY IF EXISTS fee_structure_items_read_scope ON public.fee_structure_items;
DROP POLICY IF EXISTS fee_structure_items_write_scope ON public.fee_structure_items;
ALTER TABLE public.fee_structure_items NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.fee_structure_items DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS fee_invoices_tenant_isolation ON public.fee_invoices;
DROP POLICY IF EXISTS fee_invoices_tenant_isolation_permissive ON public.fee_invoices;
DROP POLICY IF EXISTS fee_invoices_tenant_or_platform_scope ON public.fee_invoices;
DROP POLICY IF EXISTS fee_invoices_self_or_platform ON public.fee_invoices;
DROP POLICY IF EXISTS fee_invoices_tenant_or_self ON public.fee_invoices;
DROP POLICY IF EXISTS fee_invoices_read_scope ON public.fee_invoices;
DROP POLICY IF EXISTS fee_invoices_write_scope ON public.fee_invoices;
ALTER TABLE public.fee_invoices NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.fee_invoices DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS fee_invoice_items_tenant_isolation ON public.fee_invoice_items;
DROP POLICY IF EXISTS fee_invoice_items_tenant_isolation_permissive ON public.fee_invoice_items;
DROP POLICY IF EXISTS fee_invoice_items_tenant_or_platform_scope ON public.fee_invoice_items;
DROP POLICY IF EXISTS fee_invoice_items_self_or_platform ON public.fee_invoice_items;
DROP POLICY IF EXISTS fee_invoice_items_tenant_or_self ON public.fee_invoice_items;
DROP POLICY IF EXISTS fee_invoice_items_read_scope ON public.fee_invoice_items;
DROP POLICY IF EXISTS fee_invoice_items_write_scope ON public.fee_invoice_items;
ALTER TABLE public.fee_invoice_items NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.fee_invoice_items DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS fee_concessions_tenant_isolation ON public.fee_concessions;
DROP POLICY IF EXISTS fee_concessions_tenant_isolation_permissive ON public.fee_concessions;
DROP POLICY IF EXISTS fee_concessions_tenant_or_platform_scope ON public.fee_concessions;
DROP POLICY IF EXISTS fee_concessions_self_or_platform ON public.fee_concessions;
DROP POLICY IF EXISTS fee_concessions_tenant_or_self ON public.fee_concessions;
DROP POLICY IF EXISTS fee_concessions_read_scope ON public.fee_concessions;
DROP POLICY IF EXISTS fee_concessions_write_scope ON public.fee_concessions;
ALTER TABLE public.fee_concessions NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.fee_concessions DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS payments_tenant_isolation ON public.payments;
DROP POLICY IF EXISTS payments_tenant_isolation_permissive ON public.payments;
DROP POLICY IF EXISTS payments_tenant_or_platform_scope ON public.payments;
DROP POLICY IF EXISTS payments_self_or_platform ON public.payments;
DROP POLICY IF EXISTS payments_tenant_or_self ON public.payments;
DROP POLICY IF EXISTS payments_read_scope ON public.payments;
DROP POLICY IF EXISTS payments_write_scope ON public.payments;
ALTER TABLE public.payments NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.payments DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS payment_allocations_tenant_isolation ON public.payment_allocations;
DROP POLICY IF EXISTS payment_allocations_tenant_isolation_permissive ON public.payment_allocations;
DROP POLICY IF EXISTS payment_allocations_tenant_or_platform_scope ON public.payment_allocations;
DROP POLICY IF EXISTS payment_allocations_self_or_platform ON public.payment_allocations;
DROP POLICY IF EXISTS payment_allocations_tenant_or_self ON public.payment_allocations;
DROP POLICY IF EXISTS payment_allocations_read_scope ON public.payment_allocations;
DROP POLICY IF EXISTS payment_allocations_write_scope ON public.payment_allocations;
ALTER TABLE public.payment_allocations NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.payment_allocations DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS fee_receipts_tenant_isolation ON public.fee_receipts;
DROP POLICY IF EXISTS fee_receipts_tenant_isolation_permissive ON public.fee_receipts;
DROP POLICY IF EXISTS fee_receipts_tenant_or_platform_scope ON public.fee_receipts;
DROP POLICY IF EXISTS fee_receipts_self_or_platform ON public.fee_receipts;
DROP POLICY IF EXISTS fee_receipts_tenant_or_self ON public.fee_receipts;
DROP POLICY IF EXISTS fee_receipts_read_scope ON public.fee_receipts;
DROP POLICY IF EXISTS fee_receipts_write_scope ON public.fee_receipts;
ALTER TABLE public.fee_receipts NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.fee_receipts DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS fee_refunds_tenant_isolation ON public.fee_refunds;
DROP POLICY IF EXISTS fee_refunds_tenant_isolation_permissive ON public.fee_refunds;
DROP POLICY IF EXISTS fee_refunds_tenant_or_platform_scope ON public.fee_refunds;
DROP POLICY IF EXISTS fee_refunds_self_or_platform ON public.fee_refunds;
DROP POLICY IF EXISTS fee_refunds_tenant_or_self ON public.fee_refunds;
DROP POLICY IF EXISTS fee_refunds_read_scope ON public.fee_refunds;
DROP POLICY IF EXISTS fee_refunds_write_scope ON public.fee_refunds;
ALTER TABLE public.fee_refunds NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.fee_refunds DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS fee_ledger_entries_tenant_isolation ON public.fee_ledger_entries;
DROP POLICY IF EXISTS fee_ledger_entries_tenant_isolation_permissive ON public.fee_ledger_entries;
DROP POLICY IF EXISTS fee_ledger_entries_tenant_or_platform_scope ON public.fee_ledger_entries;
DROP POLICY IF EXISTS fee_ledger_entries_self_or_platform ON public.fee_ledger_entries;
DROP POLICY IF EXISTS fee_ledger_entries_tenant_or_self ON public.fee_ledger_entries;
DROP POLICY IF EXISTS fee_ledger_entries_read_scope ON public.fee_ledger_entries;
DROP POLICY IF EXISTS fee_ledger_entries_write_scope ON public.fee_ledger_entries;
ALTER TABLE public.fee_ledger_entries NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.fee_ledger_entries DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS accounts_tenant_isolation ON public.accounts;
DROP POLICY IF EXISTS accounts_tenant_isolation_permissive ON public.accounts;
DROP POLICY IF EXISTS accounts_tenant_or_platform_scope ON public.accounts;
DROP POLICY IF EXISTS accounts_self_or_platform ON public.accounts;
DROP POLICY IF EXISTS accounts_tenant_or_self ON public.accounts;
DROP POLICY IF EXISTS accounts_read_scope ON public.accounts;
DROP POLICY IF EXISTS accounts_write_scope ON public.accounts;
ALTER TABLE public.accounts NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.accounts DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS journal_entries_tenant_isolation ON public.journal_entries;
DROP POLICY IF EXISTS journal_entries_tenant_isolation_permissive ON public.journal_entries;
DROP POLICY IF EXISTS journal_entries_tenant_or_platform_scope ON public.journal_entries;
DROP POLICY IF EXISTS journal_entries_self_or_platform ON public.journal_entries;
DROP POLICY IF EXISTS journal_entries_tenant_or_self ON public.journal_entries;
DROP POLICY IF EXISTS journal_entries_read_scope ON public.journal_entries;
DROP POLICY IF EXISTS journal_entries_write_scope ON public.journal_entries;
ALTER TABLE public.journal_entries NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.journal_entries DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS journal_entry_lines_tenant_isolation ON public.journal_entry_lines;
DROP POLICY IF EXISTS journal_entry_lines_tenant_isolation_permissive ON public.journal_entry_lines;
DROP POLICY IF EXISTS journal_entry_lines_tenant_or_platform_scope ON public.journal_entry_lines;
DROP POLICY IF EXISTS journal_entry_lines_self_or_platform ON public.journal_entry_lines;
DROP POLICY IF EXISTS journal_entry_lines_tenant_or_self ON public.journal_entry_lines;
DROP POLICY IF EXISTS journal_entry_lines_read_scope ON public.journal_entry_lines;
DROP POLICY IF EXISTS journal_entry_lines_write_scope ON public.journal_entry_lines;
ALTER TABLE public.journal_entry_lines NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.journal_entry_lines DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS vendors_tenant_isolation ON public.vendors;
DROP POLICY IF EXISTS vendors_tenant_isolation_permissive ON public.vendors;
DROP POLICY IF EXISTS vendors_tenant_or_platform_scope ON public.vendors;
DROP POLICY IF EXISTS vendors_self_or_platform ON public.vendors;
DROP POLICY IF EXISTS vendors_tenant_or_self ON public.vendors;
DROP POLICY IF EXISTS vendors_read_scope ON public.vendors;
DROP POLICY IF EXISTS vendors_write_scope ON public.vendors;
ALTER TABLE public.vendors NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.vendors DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS expenses_tenant_isolation ON public.expenses;
DROP POLICY IF EXISTS expenses_tenant_isolation_permissive ON public.expenses;
DROP POLICY IF EXISTS expenses_tenant_or_platform_scope ON public.expenses;
DROP POLICY IF EXISTS expenses_self_or_platform ON public.expenses;
DROP POLICY IF EXISTS expenses_tenant_or_self ON public.expenses;
DROP POLICY IF EXISTS expenses_read_scope ON public.expenses;
DROP POLICY IF EXISTS expenses_write_scope ON public.expenses;
ALTER TABLE public.expenses NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.expenses DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS payment_gateway_events_tenant_isolation ON public.payment_gateway_events;
DROP POLICY IF EXISTS payment_gateway_events_tenant_isolation_permissive ON public.payment_gateway_events;
DROP POLICY IF EXISTS payment_gateway_events_tenant_or_platform_scope ON public.payment_gateway_events;
DROP POLICY IF EXISTS payment_gateway_events_self_or_platform ON public.payment_gateway_events;
DROP POLICY IF EXISTS payment_gateway_events_tenant_or_self ON public.payment_gateway_events;
DROP POLICY IF EXISTS payment_gateway_events_read_scope ON public.payment_gateway_events;
DROP POLICY IF EXISTS payment_gateway_events_write_scope ON public.payment_gateway_events;
ALTER TABLE public.payment_gateway_events NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.payment_gateway_events DISABLE ROW LEVEL SECURITY;

DROP TABLE expenses;

DROP TABLE fee_concessions;

DROP TABLE fee_invoice_items;

DROP TABLE fee_ledger_entries;

DROP TABLE fee_receipts;

DROP TABLE fee_refunds;

DROP TABLE fee_structure_items;

DROP TABLE journal_entry_lines;

DROP TABLE payment_allocations;

DROP TABLE payment_gateway_events;

DROP TABLE vendors;

DROP TABLE fee_categories;

DROP TABLE fee_structures;

DROP TABLE accounts;

DROP TABLE journal_entries;

DROP TABLE fee_invoices;

DROP TABLE payments;

DELETE FROM public.__ef_migrations_finance
WHERE migration_id = '20261227224949_InitialFinance';

COMMIT;


