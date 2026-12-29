-- Rollback V016: remove DevOps feature flags, sales trial leads, partners, and immutable commission ledger.
START TRANSACTION;

DROP TABLE IF EXISTS public.platform_feature_flags;
DROP TABLE IF EXISTS public.platform_partner_commissions;
DROP TABLE IF EXISTS public.platform_trial_leads;
DROP TABLE IF EXISTS public.platform_partners;
DELETE FROM public.__ef_migrations_platform WHERE migration_id = '20261228212856_AddDevOpsSalesCompliance';

COMMIT;
