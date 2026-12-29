-- Rollback V014: remove SaaS control-plane support, access grants, notices, and immutable invoice ledger objects.
START TRANSACTION;

DROP TABLE IF EXISTS public.platform_notices;
DROP TABLE IF EXISTS public.platform_support_access_grants;
DROP TABLE IF EXISTS public.platform_support_ticket_messages;
DROP TABLE IF EXISTS public.subscription_invoice_transactions;
DROP TABLE IF EXISTS public.platform_support_tickets;
ALTER TABLE public.subscription_invoices DROP CONSTRAINT IF EXISTS ak_subscription_invoices_tenant_id;
DROP SEQUENCE IF EXISTS public.support_ticket_seq;
DROP SEQUENCE IF EXISTS public.saas_invoice_seq;
DELETE FROM public.__ef_migrations_platform WHERE migration_id = '20261228205352_AddPlatformControlPlaneOps';

COMMIT;
