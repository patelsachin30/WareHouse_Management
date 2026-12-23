-- =============================================================================
-- GrainStock Pro - Database Bootstrap Script
-- =============================================================================
-- Run this script as a PostgreSQL superuser (e.g., postgres) to create the
-- local development database. Schema migrations (organizations, users, traders,
-- commodities, godowns, stacks, weighments, lots, warehouse receipts, releases)
-- will be added in subsequent phases.
--
-- Design Conventions for GrainStock Pro:
--   1. Multi-tenant isolation: every tenant-scoped table includes organization_id
--      (UUID or BIGINT) with appropriate foreign keys and composite indexes.
--   2. Precision: use NUMERIC(18, 3) for weights (kg/MT/quintal) and
--      NUMERIC(18, 2) for financial amounts. Never use FLOAT/DOUBLE.
--   3. Audit fields on transactional tables:
--      created_at TIMESTAMPTZ, created_by, updated_at TIMESTAMPTZ, updated_by,
--      is_deleted BOOLEAN DEFAULT FALSE.
--   4. Security: store password hashes (Argon2id/BCrypt/PBKDF2), never plain text.
--   5. Transactions: execute all stock-changing operations inside DB transactions.
-- =============================================================================

-- For development:
CREATE DATABASE grainstock_pro_dev
    WITH
    OWNER = postgres
    ENCODING = 'UTF8'
    CONNECTION LIMIT = -1;

-- Note: Connect to grainstock_pro_dev before running future table scripts:
-- \c grainstock_pro_dev
-- CREATE EXTENSION IF NOT EXISTS "pgcrypto";
