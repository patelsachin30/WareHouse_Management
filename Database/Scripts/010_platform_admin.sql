-- =============================================================================
-- GrainStock Pro - 010: SaaS Platform Admin Organization, Role & Seed User
-- Target: PostgreSQL 15+ (Idempotent — safe to re-run on local & Neon DB)
--
-- DEFAULT PLATFORM ADMIN LOGIN (CHANGE PASSWORD IMMEDIATELY AFTER FIRST LOGIN!):
--   Organization Code : GRAIN-PLATFORM
--   Username / Email  : platform_admin / platform@grainstockpro.dev
--   Password          : PlatformAdmin@123
--
-- Security Model:
--   - PLATFORM_ADMIN belongs ONLY to the system organization 'GRAIN-PLATFORM'.
--   - Only PLATFORM_ADMIN can access /api/platform/** to onboard/manage client orgs.
--   - Client SUPER_ADMIN users receive 403 Forbidden on /api/platform/**.
-- =============================================================================

BEGIN;

-- 1. System Platform Organization
INSERT INTO Organization_Master (
    Organization_Code, Organization_Name, Legal_Name,
    Email, Phone, Address_Line1, City, State, Pincode,
    Subscription_Plan, Subscription_Status, Max_Warehouses, Is_Active
)
VALUES (
    'GRAIN-PLATFORM', 'GrainStock Pro Platform', 'GrainStock Pro SaaS Platform',
    'platform@grainstockpro.dev', '+91-9000000000',
    'Platform Operations HQ', 'Indore', 'Madhya Pradesh', '452001',
    'ENTERPRISE', 'ACTIVE', 999, TRUE
)
ON CONFLICT (Organization_Code) DO NOTHING;

-- 2. PLATFORM_ADMIN System Role (scoped to GRAIN-PLATFORM only)
INSERT INTO Role_Master (
    Organization_Id, Role_Code, Role_Name, Description, Is_System_Role, Is_Active
)
SELECT
    o.Organization_Id,
    'PLATFORM_ADMIN',
    'Platform Admin',
    'SaaS owner role for onboarding and managing client warehouse organizations',
    TRUE,
    TRUE
FROM Organization_Master o
WHERE o.Organization_Code = 'GRAIN-PLATFORM'
ON CONFLICT (Organization_Id, Role_Code) DO NOTHING;

-- 3. PLATFORM_ADMIN Default User (BCrypt hashed via pgcrypto)
INSERT INTO User_Master (
    Organization_Id, Role_Id, Username, Email, Mobile_No, Full_Name,
    Password_Hash, Password_Changed_On, Is_Email_Verified, Is_Active
)
SELECT
    o.Organization_Id,
    r.Role_Id,
    'platform_admin',
    'platform@grainstockpro.dev',
    '+91-9000000000',
    'Platform Administrator',
    crypt('PlatformAdmin@123', gen_salt('bf', 10)),
    NOW(),
    TRUE,
    TRUE
FROM Organization_Master o
INNER JOIN Role_Master r
    ON r.Organization_Id = o.Organization_Id
   AND r.Role_Code = 'PLATFORM_ADMIN'
WHERE o.Organization_Code = 'GRAIN-PLATFORM'
  AND NOT EXISTS (
      SELECT 1 FROM User_Master u
      WHERE u.Organization_Id = o.Organization_Id
        AND LOWER(u.Username) = 'platform_admin'
  );

COMMIT;
