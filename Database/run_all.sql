-- =============================================================================
-- GrainStock Pro - Master Schema Runner
-- Run against the target database (e.g., grainstock_pro_dev):
--   psql -U postgres -d grainstock_pro_dev -v ON_ERROR_STOP=1 -f Database/run_all.sql
-- =============================================================================

\set ON_ERROR_STOP on

\echo '==> Running 001_extensions_and_functions.sql'
\ir Scripts/001_extensions_and_functions.sql

\echo '==> Running 002_master_tables.sql'
\ir Scripts/002_master_tables.sql

\echo '==> Running 003_transaction_tables.sql'
\ir Scripts/003_transaction_tables.sql

\echo '==> Running 004_indexes_and_triggers.sql'
\ir Scripts/004_indexes_and_triggers.sql

\echo '==> Running 005_seed_dev_data.sql'
\ir Scripts/005_seed_dev_data.sql

\echo '==> Running 006_quality_inspector_name.sql'
\ir Scripts/006_quality_inspector_name.sql

\echo '==> Running 007_receipt_audit_history.sql'
\ir Scripts/007_receipt_audit_history.sql

\echo '==> Running 008_billing_rate_config.sql'
\ir Scripts/008_billing_rate_config.sql

\echo '==> Running 009_audit_hardening_and_transfers.sql'
\ir Scripts/009_audit_hardening_and_transfers.sql

\echo '==> GrainStock Pro database setup completed successfully!'
SELECT table_name
FROM information_schema.tables
WHERE table_schema = 'public' AND table_type = 'BASE TABLE'
ORDER BY table_name;
