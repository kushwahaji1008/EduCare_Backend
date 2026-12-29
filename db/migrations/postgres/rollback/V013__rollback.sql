-- Rollback V013: restore legacy role codes on users (re-run IdentityCatalogSeeder from previous revision for role templates).
START TRANSACTION;

UPDATE public.users
   SET platform_role_code = CASE platform_role_code
       WHEN 'PlatformOpsManager' THEN 'PlatformOperationsManager'
       WHEN 'PlatformBilling' THEN 'PlatformBillingManager'
       WHEN 'PlatformSupport' THEN 'PlatformSupportAgent'
       WHEN 'PlatformSecurityAuditor' THEN 'PlatformAuditor'
       ELSE platform_role_code
   END
 WHERE platform_role_code IN (
     'PlatformOpsManager',
     'PlatformBilling',
     'PlatformSupport',
     'PlatformSecurityAuditor'
 );

COMMIT;
