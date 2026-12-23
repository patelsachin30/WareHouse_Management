-- =============================================================================
-- GrainStock Pro - 001: Extensions & Shared Trigger Functions
-- Target: PostgreSQL 15+
-- =============================================================================

CREATE EXTENSION IF NOT EXISTS pgcrypto;

-- Automatically updates Modified_On timestamp on row updates.
CREATE OR REPLACE FUNCTION fn_set_modified_on()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
BEGIN
    NEW.Modified_On := NOW();
    RETURN NEW;
END;
$$;

-- Helper: prevents hard mutation of immutable append-only ledger rows.
CREATE OR REPLACE FUNCTION fn_prevent_ledger_mutation()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
BEGIN
    RAISE EXCEPTION 'Table % is append-only. Use a reversal entry instead of %.', TG_TABLE_NAME, TG_OP;
END;
$$;
