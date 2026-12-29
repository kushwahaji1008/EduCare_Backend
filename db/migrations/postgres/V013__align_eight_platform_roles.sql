-- V013: Align global SaaS control-plane staff roles from legacy 7-role codes to the canonical 8-role codes.
START TRANSACTION;

UPDATE public.users
   SET platform_role_code = CASE platform_role_code
       WHEN 'PlatformOperationsManager' THEN 'PlatformOpsManager'
       WHEN 'PlatformBillingManager' THEN 'PlatformBilling'
       WHEN 'PlatformSupportAgent' THEN 'PlatformSupport'
       WHEN 'PlatformSecurityManager' THEN 'PlatformSecurityAuditor'
       WHEN 'PlatformAuditor' THEN 'PlatformSecurityAuditor'
       ELSE platform_role_code
   END
 WHERE platform_role_code IN (
     'PlatformOperationsManager',
     'PlatformBillingManager',
     'PlatformSupportAgent',
     'PlatformSecurityManager',
     'PlatformAuditor'
 );

DELETE FROM public.role_permissions rp
 USING public.roles r
 WHERE rp.role_id = r.id
   AND r.tenant_id IS NULL
   AND r.is_system = true
   AND r.code IN ('PlatformOperationsManager', 'PlatformBillingManager', 'PlatformSupportAgent', 'PlatformSecurityManager', 'PlatformAuditor')
   AND NOT EXISTS (SELECT 1 FROM public.user_roles ur WHERE ur.role_id = r.id);

DELETE FROM public.roles r
 WHERE r.tenant_id IS NULL
   AND r.is_system = true
   AND r.code IN ('PlatformOperationsManager', 'PlatformBillingManager', 'PlatformSupportAgent', 'PlatformSecurityManager', 'PlatformAuditor')
   AND NOT EXISTS (SELECT 1 FROM public.user_roles ur WHERE ur.role_id = r.id);

COMMIT;
