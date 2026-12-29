-- Rollback V015: remove dynamic feature_catalog, tenant_feature_overrides, and plan pricing/limit columns.
START TRANSACTION;

DROP TABLE IF EXISTS public.tenant_feature_overrides;
DROP TABLE IF EXISTS public.feature_catalog;
ALTER TABLE public.subscription_plans DROP COLUMN IF EXISTS annual_price;
ALTER TABLE public.subscription_plans DROP COLUMN IF EXISTS monthly_price;
ALTER TABLE public.plan_features DROP COLUMN IF EXISTS limit_value;
DELETE FROM public.__ef_migrations_platform WHERE migration_id = '20261228211829_AddFeatureCatalogAndOverrides';

COMMIT;
