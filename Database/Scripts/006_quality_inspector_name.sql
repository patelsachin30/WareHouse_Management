-- =============================================================================
-- GrainStock Pro - 006: Add Inspector_Name column to Quality_Test
-- Target: PostgreSQL 15+ (Idempotent)
-- =============================================================================

ALTER TABLE Quality_Test
    ADD COLUMN IF NOT EXISTS Inspector_Name VARCHAR(150) NULL;
