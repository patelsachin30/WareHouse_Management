-- =============================================================================
-- GrainStock Pro - 009: Audit Hardening, Cross-Owner Composite FKs,
-- Billing Overlap Prevention, Receipt Reprint Count & Stack Transfer Table
-- Target: PostgreSQL 15+ (Idempotent)
-- =============================================================================

-- 1. Enable btree_gist for overlapping billing-period exclusion constraints
CREATE EXTENSION IF NOT EXISTS btree_gist;

-- 2. Partial unique index: prevent double-receipting the same lot across active receipts (C-7)
CREATE UNIQUE INDEX IF NOT EXISTS ux_rcpt_det_active_lot
    ON Receipt_Detail (Organization_Id, Lot_Id)
    WHERE Line_Status <> 'CANCELLED';

-- 3. Single base unit per organization enforcement (H-4)
CREATE UNIQUE INDEX IF NOT EXISTS ux_unit_single_base_per_org
    ON Unit_Master (Organization_Id)
    WHERE Is_Base_Unit = TRUE AND Is_Active = TRUE;

-- 4. Allow multiple varieties of the same grain name per org (M-4)
DO $$
BEGIN
    IF EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'uq_grain_org_name' AND conrelid = 'grain_master'::regclass
    ) THEN
        ALTER TABLE Grain_Master DROP CONSTRAINT uq_grain_org_name;
    END IF;
END $$;

CREATE UNIQUE INDEX IF NOT EXISTS ux_grain_org_name_variety
    ON Grain_Master (Organization_Id, LOWER(Grain_Name), LOWER(COALESCE(Variety_Name, '')));

-- 5. Link Billing_Rate_Config to Storage_Charges & relax Billable_Weight > 0 for FLAT/BAG modes (H-7)
ALTER TABLE Storage_Charges
    ADD COLUMN IF NOT EXISTS Rate_Config_Id BIGINT NULL,
    ADD COLUMN IF NOT EXISTS Rate_Method    VARCHAR(30) NULL,
    ADD COLUMN IF NOT EXISTS Billable_Bags  INTEGER NOT NULL DEFAULT 0;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'uq_brc_org_id' AND conrelid = 'billing_rate_config'::regclass
    ) THEN
        ALTER TABLE Billing_Rate_Config
            ADD CONSTRAINT uq_brc_org_id UNIQUE (Organization_Id, Rate_Config_Id);
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'fk_charge_rate_config' AND conrelid = 'storage_charges'::regclass
    ) THEN
        ALTER TABLE Storage_Charges
            ADD CONSTRAINT fk_charge_rate_config
            FOREIGN KEY (Organization_Id, Rate_Config_Id)
            REFERENCES Billing_Rate_Config (Organization_Id, Rate_Config_Id);
    END IF;
END $$;

-- Relax billable_weight CHECK to allow 0 for FLAT_AMOUNT or bag-only billing
DO $$
DECLARE
    con_name TEXT;
BEGIN
    SELECT c.conname INTO con_name
    FROM pg_constraint c
    WHERE c.conrelid = 'storage_charges'::regclass
      AND c.contype = 'c'
      AND pg_get_constraintdef(c.oid) ILIKE '%billable_weight > 0%';
    IF con_name IS NOT NULL THEN
        EXECUTE format('ALTER TABLE Storage_Charges DROP CONSTRAINT %I;', con_name);
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'ck_charge_billable_weight_nonneg' AND conrelid = 'storage_charges'::regclass
    ) THEN
        ALTER TABLE Storage_Charges
            ADD CONSTRAINT ck_charge_billable_weight_nonneg CHECK (Billable_Weight >= 0);
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'ck_charge_billable_bags_nonneg' AND conrelid = 'storage_charges'::regclass
    ) THEN
        ALTER TABLE Storage_Charges
            ADD CONSTRAINT ck_charge_billable_bags_nonneg CHECK (Billable_Bags >= 0);
    END IF;
END $$;

-- GST exclusivity checks on Storage_Charges & Billing_Rate_Config (M-3)
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'ck_charge_gst_exclusivity' AND conrelid = 'storage_charges'::regclass
    ) THEN
        ALTER TABLE Storage_Charges
            ADD CONSTRAINT ck_charge_gst_exclusivity
            CHECK (NOT (IGST_Pct > 0 AND (CGST_Pct > 0 OR SGST_Pct > 0)));
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'ck_brc_gst_exclusivity' AND conrelid = 'billing_rate_config'::regclass
    ) THEN
        ALTER TABLE Billing_Rate_Config
            ADD CONSTRAINT ck_brc_gst_exclusivity
            CHECK (NOT (Default_IGST_Pct > 0 AND (Default_CGST_Pct > 0 OR Default_SGST_Pct > 0)));
    END IF;
END $$;

-- 6. Prevent overlapping non-cancelled storage charge periods (C-5)
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'ex_charge_no_overlap' AND conrelid = 'storage_charges'::regclass
    ) THEN
        ALTER TABLE Storage_Charges
            ADD CONSTRAINT ex_charge_no_overlap
            EXCLUDE USING gist (
                Organization_Id WITH =,
                Lot_Id WITH =,
                Charge_Type WITH =,
                daterange(Billing_From, Billing_To, '[]') WITH &&
            )
            WHERE (Is_Cancelled = FALSE);
    END IF;
END $$;

-- 7. Reprint counter on Warehouse_Receipt (L-4)
ALTER TABLE Warehouse_Receipt
    ADD COLUMN IF NOT EXISTS Reprint_Count INTEGER NOT NULL DEFAULT 0 CHECK (Reprint_Count >= 0);

-- 8. Reversal lineage & distinct reversal source types on ledgers (M-6, H-13)
ALTER TABLE Stock_Ledger
    ADD COLUMN IF NOT EXISTS Reversal_Of_Ledger_Id BIGINT NULL;

ALTER TABLE Trader_Ledger
    ADD COLUMN IF NOT EXISTS Reversal_Of_Ledger_Id BIGINT NULL;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'fk_stk_ledger_reversal_of' AND conrelid = 'stock_ledger'::regclass
    ) THEN
        ALTER TABLE Stock_Ledger
            ADD CONSTRAINT fk_stk_ledger_reversal_of
            FOREIGN KEY (Reversal_Of_Ledger_Id) REFERENCES Stock_Ledger (Stock_Ledger_Id);
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'fk_trader_ledger_reversal_of' AND conrelid = 'trader_ledger'::regclass
    ) THEN
        ALTER TABLE Trader_Ledger
            ADD CONSTRAINT fk_trader_ledger_reversal_of
            FOREIGN KEY (Reversal_Of_Ledger_Id) REFERENCES Trader_Ledger (Trader_Ledger_Id);
    END IF;
END $$;

-- Allow CHARGE_REVERSAL / PAYMENT_REVERSAL source types on Trader_Ledger
DO $$
DECLARE
    con_name TEXT;
BEGIN
    SELECT c.conname INTO con_name
    FROM pg_constraint c
    WHERE c.conrelid = 'trader_ledger'::regclass
      AND c.contype = 'c'
      AND pg_get_constraintdef(c.oid) ILIKE '%source_type%';
    IF con_name IS NOT NULL THEN
        EXECUTE format('ALTER TABLE Trader_Ledger DROP CONSTRAINT %I;', con_name);
    END IF;
    ALTER TABLE Trader_Ledger
        ADD CONSTRAINT ck_trader_ledger_source_type
        CHECK (Source_Type IN ('OPENING', 'CHARGE', 'PAYMENT', 'REFUND', 'CREDIT_NOTE', 'DEBIT_NOTE', 'REVERSAL', 'CHARGE_REVERSAL', 'PAYMENT_REVERSAL'));
END $$;

-- 9. Cross-owner composite unique keys & composite FKs within same organization (C-2)
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_inward_org_id_wh_tr_gr') THEN
        ALTER TABLE Inward_Transaction ADD CONSTRAINT uq_inward_org_id_wh_tr_gr UNIQUE (Organization_Id, Inward_Id, Warehouse_Id, Trader_Id, Grain_Id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_lot_org_id_wh_tr_gr') THEN
        ALTER TABLE Lot_Master ADD CONSTRAINT uq_lot_org_id_wh_tr_gr UNIQUE (Organization_Id, Lot_Id, Warehouse_Id, Trader_Id, Grain_Id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_lot_org_id_gr') THEN
        ALTER TABLE Lot_Master ADD CONSTRAINT uq_lot_org_id_gr UNIQUE (Organization_Id, Lot_Id, Grain_Id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_lot_org_id_wh') THEN
        ALTER TABLE Lot_Master ADD CONSTRAINT uq_lot_org_id_wh UNIQUE (Organization_Id, Lot_Id, Warehouse_Id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_alloc_org_lot_alloc_loc') THEN
        ALTER TABLE Lot_Allocation ADD CONSTRAINT uq_alloc_org_lot_alloc_loc UNIQUE (Organization_Id, Lot_Id, Allocation_Id, Warehouse_Id, Godown_Id, Stack_Id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_receipt_org_id_wh_tr') THEN
        ALTER TABLE Warehouse_Receipt ADD CONSTRAINT uq_receipt_org_id_wh_tr UNIQUE (Organization_Id, Receipt_Id, Warehouse_Id, Trader_Id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_charge_org_id_tr_wh') THEN
        ALTER TABLE Storage_Charges ADD CONSTRAINT uq_charge_org_id_tr_wh UNIQUE (Organization_Id, Charge_Id, Trader_Id, Warehouse_Id);
    END IF;

    -- Enforce Lot_Master matches parent Inward_Transaction (Warehouse, Trader, Grain)
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_lot_inward_owner') THEN
        ALTER TABLE Lot_Master ADD CONSTRAINT fk_lot_inward_owner
            FOREIGN KEY (Organization_Id, Inward_Id, Warehouse_Id, Trader_Id, Grain_Id)
            REFERENCES Inward_Transaction (Organization_Id, Inward_Id, Warehouse_Id, Trader_Id, Grain_Id);
    END IF;

    -- Enforce Lot_Allocation.Warehouse_Id matches Lot_Master.Warehouse_Id
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_alloc_lot_wh') THEN
        ALTER TABLE Lot_Allocation ADD CONSTRAINT fk_alloc_lot_wh
            FOREIGN KEY (Organization_Id, Lot_Id, Warehouse_Id)
            REFERENCES Lot_Master (Organization_Id, Lot_Id, Warehouse_Id);
    END IF;

    -- Enforce Receipt_Detail.Grain_Id matches Lot_Master.Grain_Id
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_rcpt_det_lot_grain') THEN
        ALTER TABLE Receipt_Detail ADD CONSTRAINT fk_rcpt_det_lot_grain
            FOREIGN KEY (Organization_Id, Lot_Id, Grain_Id)
            REFERENCES Lot_Master (Organization_Id, Lot_Id, Grain_Id);
    END IF;

    -- Enforce Outward_Transaction.Receipt_Id belongs to same (Org, Warehouse, Trader)
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_outward_receipt_owner') THEN
        ALTER TABLE Outward_Transaction ADD CONSTRAINT fk_outward_receipt_owner
            FOREIGN KEY (Organization_Id, Receipt_Id, Warehouse_Id, Trader_Id)
            REFERENCES Warehouse_Receipt (Organization_Id, Receipt_Id, Warehouse_Id, Trader_Id);
    END IF;

    -- Enforce Outward_Detail matches Lot_Allocation location & Lot_Master grain
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_out_det_alloc_loc') THEN
        ALTER TABLE Outward_Detail ADD CONSTRAINT fk_out_det_alloc_loc
            FOREIGN KEY (Organization_Id, Lot_Id, Allocation_Id, Warehouse_Id, Godown_Id, Stack_Id)
            REFERENCES Lot_Allocation (Organization_Id, Lot_Id, Allocation_Id, Warehouse_Id, Godown_Id, Stack_Id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_out_det_lot_grain') THEN
        ALTER TABLE Outward_Detail ADD CONSTRAINT fk_out_det_lot_grain
            FOREIGN KEY (Organization_Id, Lot_Id, Grain_Id)
            REFERENCES Lot_Master (Organization_Id, Lot_Id, Grain_Id);
    END IF;

    -- Enforce Stock_Ledger matches Lot_Master (Warehouse, Trader, Grain)
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_stk_ledger_lot_owner') THEN
        ALTER TABLE Stock_Ledger ADD CONSTRAINT fk_stk_ledger_lot_owner
            FOREIGN KEY (Organization_Id, Lot_Id, Warehouse_Id, Trader_Id, Grain_Id)
            REFERENCES Lot_Master (Organization_Id, Lot_Id, Warehouse_Id, Trader_Id, Grain_Id);
    END IF;

    -- Enforce Storage_Charges matches Lot_Master & Warehouse_Receipt (Warehouse, Trader)
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_lot_org_id_wh_tr') THEN
        ALTER TABLE Lot_Master ADD CONSTRAINT uq_lot_org_id_wh_tr UNIQUE (Organization_Id, Lot_Id, Warehouse_Id, Trader_Id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_charge_lot_owner') THEN
        ALTER TABLE Storage_Charges ADD CONSTRAINT fk_charge_lot_owner
            FOREIGN KEY (Organization_Id, Lot_Id, Warehouse_Id, Trader_Id)
            REFERENCES Lot_Master (Organization_Id, Lot_Id, Warehouse_Id, Trader_Id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_charge_receipt_owner') THEN
        ALTER TABLE Storage_Charges ADD CONSTRAINT fk_charge_receipt_owner
            FOREIGN KEY (Organization_Id, Receipt_Id, Warehouse_Id, Trader_Id)
            REFERENCES Warehouse_Receipt (Organization_Id, Receipt_Id, Warehouse_Id, Trader_Id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_payment_charge_owner') THEN
        ALTER TABLE Payment_Transaction ADD CONSTRAINT fk_payment_charge_owner
            FOREIGN KEY (Organization_Id, Charge_Id, Trader_Id, Warehouse_Id)
            REFERENCES Storage_Charges (Organization_Id, Charge_Id, Trader_Id, Warehouse_Id);
    END IF;
END $$;

-- 10. Convert single-column User_Id audit/actor FKs on tenant tables to composite (Organization_Id, <col>) FKs (H-1)
DO $$
DECLARE
    rec RECORD;
    col_name TEXT;
BEGIN
    FOR rec IN
        SELECT
            con.conname,
            cls.relname AS table_name,
            att.attname AS column_name
        FROM pg_constraint con
        JOIN pg_class cls ON cls.oid = con.conrelid
        JOIN pg_namespace nsp ON nsp.oid = cls.relnamespace
        JOIN pg_attribute att ON att.attrelid = con.conrelid AND att.attnum = con.conkey[1]
        WHERE nsp.nspname = 'public'
          AND con.contype = 'f'
          AND con.confrelid = 'user_master'::regclass
          AND array_length(con.conkey, 1) = 1
          AND cls.relname <> 'organization_master'
    LOOP
        col_name := rec.column_name;
        EXECUTE format('ALTER TABLE %I DROP CONSTRAINT %I;', rec.table_name, rec.conname);
        EXECUTE format(
            'ALTER TABLE %I ADD CONSTRAINT %I FOREIGN KEY (Organization_Id, %I) REFERENCES User_Master (Organization_Id, User_Id);',
            rec.table_name, rec.conname, col_name
        );
    END LOOP;
END $$;

-- 11. Convert ON DELETE CASCADE on Warehouse_Receipt_Audit to RESTRICT & add immutability triggers (M-1)
DO $$
BEGIN
    IF EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'fk_wr_audit_receipt' AND conrelid = 'warehouse_receipt_audit'::regclass
    ) THEN
        ALTER TABLE Warehouse_Receipt_Audit DROP CONSTRAINT fk_wr_audit_receipt;
        ALTER TABLE Warehouse_Receipt_Audit
            ADD CONSTRAINT fk_wr_audit_receipt
            FOREIGN KEY (Organization_Id, Receipt_Id)
            REFERENCES Warehouse_Receipt (Organization_Id, Receipt_Id) ON DELETE RESTRICT;
    END IF;
END $$;

DROP TRIGGER IF EXISTS trg_wr_audit_immutable ON Warehouse_Receipt_Audit;
CREATE TRIGGER trg_wr_audit_immutable
    BEFORE UPDATE OR DELETE ON Warehouse_Receipt_Audit
    FOR EACH ROW EXECUTE FUNCTION fn_prevent_ledger_mutation();

DROP TRIGGER IF EXISTS trg_billing_audit_immutable ON Billing_Audit_Log;
CREATE TRIGGER trg_billing_audit_immutable
    BEFORE UPDATE OR DELETE ON Billing_Audit_Log
    FOR EACH ROW EXECUTE FUNCTION fn_prevent_ledger_mutation();

DROP TRIGGER IF EXISTS trg_billing_rate_config_set_modified_on ON Billing_Rate_Config;
CREATE TRIGGER trg_billing_rate_config_set_modified_on
    BEFORE UPDATE ON Billing_Rate_Config
    FOR EACH ROW EXECUTE FUNCTION fn_set_modified_on();

-- 12. Stack_Transfer table (Business Rule 9: zero net warehouse stock change) (H-10)
CREATE TABLE IF NOT EXISTS Stack_Transfer (
    Transfer_Id                 BIGINT GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    Organization_Id             BIGINT        NOT NULL,
    Transfer_No                 VARCHAR(40)   NOT NULL,
    Transfer_Date               DATE          NOT NULL DEFAULT CURRENT_DATE,
    Warehouse_Id                BIGINT        NOT NULL,
    Trader_Id                   BIGINT        NOT NULL,
    Grain_Id                    BIGINT        NOT NULL,
    Lot_Id                      BIGINT        NOT NULL,
    Unit_Id                     BIGINT        NOT NULL,
    From_Allocation_Id          BIGINT        NOT NULL,
    From_Godown_Id              BIGINT        NOT NULL,
    From_Stack_Id               BIGINT        NOT NULL,
    To_Allocation_Id            BIGINT        NULL,
    To_Godown_Id                BIGINT        NOT NULL,
    To_Stack_Id                 BIGINT        NOT NULL,
    Transfer_Bags               INTEGER       NOT NULL CHECK (Transfer_Bags >= 0),
    Transfer_Weight             NUMERIC(18,3) NOT NULL CHECK (Transfer_Weight > 0),
    Reason                      VARCHAR(500)  NOT NULL,
    Transfer_Status             VARCHAR(20)   NOT NULL DEFAULT 'COMPLETED'
                                CHECK (Transfer_Status IN ('COMPLETED', 'CANCELLED')),
    Is_Cancelled                BOOLEAN       NOT NULL DEFAULT FALSE,
    Cancelled_By                BIGINT        NULL,
    Cancelled_On                TIMESTAMPTZ   NULL,
    Cancellation_Reason         VARCHAR(500)  NULL,
    Created_By                  BIGINT        NULL,
    Created_On                  TIMESTAMPTZ   NOT NULL DEFAULT NOW(),
    Modified_By                 BIGINT        NULL,
    Modified_On                 TIMESTAMPTZ   NULL,
    CONSTRAINT fk_stk_trf_org FOREIGN KEY (Organization_Id) REFERENCES Organization_Master (Organization_Id),
    CONSTRAINT fk_stk_trf_lot FOREIGN KEY (Organization_Id, Lot_Id, Warehouse_Id, Trader_Id, Grain_Id)
        REFERENCES Lot_Master (Organization_Id, Lot_Id, Warehouse_Id, Trader_Id, Grain_Id),
    CONSTRAINT fk_stk_trf_unit FOREIGN KEY (Organization_Id, Unit_Id) REFERENCES Unit_Master (Organization_Id, Unit_Id),
    CONSTRAINT fk_stk_trf_from_alloc FOREIGN KEY (Organization_Id, Lot_Id, From_Allocation_Id, Warehouse_Id, From_Godown_Id, From_Stack_Id)
        REFERENCES Lot_Allocation (Organization_Id, Lot_Id, Allocation_Id, Warehouse_Id, Godown_Id, Stack_Id),
    CONSTRAINT fk_stk_trf_to_stack FOREIGN KEY (Organization_Id, Warehouse_Id, To_Godown_Id, To_Stack_Id)
        REFERENCES Stack_Master (Organization_Id, Warehouse_Id, Godown_Id, Stack_Id),
    CONSTRAINT fk_stk_trf_created_by FOREIGN KEY (Organization_Id, Created_By) REFERENCES User_Master (Organization_Id, User_Id),
    CONSTRAINT fk_stk_trf_modified_by FOREIGN KEY (Organization_Id, Modified_By) REFERENCES User_Master (Organization_Id, User_Id),
    CONSTRAINT fk_stk_trf_cancelled_by FOREIGN KEY (Organization_Id, Cancelled_By) REFERENCES User_Master (Organization_Id, User_Id),
    CONSTRAINT uq_stk_trf_org_no UNIQUE (Organization_Id, Transfer_No),
    CONSTRAINT ck_stk_trf_diff_stack CHECK (From_Stack_Id <> To_Stack_Id),
    CONSTRAINT ck_stk_trf_cancel CHECK (NOT Is_Cancelled OR (Cancelled_On IS NOT NULL AND Cancellation_Reason IS NOT NULL))
);

DROP TRIGGER IF EXISTS trg_stack_transfer_set_modified_on ON Stack_Transfer;
CREATE TRIGGER trg_stack_transfer_set_modified_on
    BEFORE UPDATE ON Stack_Transfer
    FOR EACH ROW EXECUTE FUNCTION fn_set_modified_on();

-- 13. Extra performance indexes (L-5)
CREATE INDEX IF NOT EXISTS ix_inward_org_wh_dt       ON Inward_Transaction (Organization_Id, Warehouse_Id, Inward_Date DESC);
CREATE INDEX IF NOT EXISTS ix_outward_org_wh_dt      ON Outward_Transaction (Organization_Id, Warehouse_Id, Outward_Date DESC);
CREATE INDEX IF NOT EXISTS ix_stk_ledger_org_tr_dt   ON Stock_Ledger (Organization_Id, Trader_Id, Movement_Date DESC);
CREATE INDEX IF NOT EXISTS ix_trader_ledger_org_tie  ON Trader_Ledger (Organization_Id, Trader_Id, Entry_Date DESC, Trader_Ledger_Id DESC);
CREATE INDEX IF NOT EXISTS ix_stk_trf_org_dt         ON Stack_Transfer (Organization_Id, Transfer_Date DESC, Transfer_Id DESC);
CREATE INDEX IF NOT EXISTS ix_charge_org_wh_from     ON Storage_Charges (Organization_Id, Warehouse_Id, Billing_From DESC);
