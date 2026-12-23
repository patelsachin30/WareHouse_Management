-- =============================================================================
-- GrainStock Pro - 004: Indexes, Anti-Duplicate Partial Unique Indexes & Triggers
-- Target: PostgreSQL 15+
-- =============================================================================

-- =============================================================================
-- PART 1: ANTI-DUPLICATE PARTIAL UNIQUE INDEXES
-- =============================================================================

-- Prevent duplicate submissions using optional Idempotency_Key per organization
CREATE UNIQUE INDEX IF NOT EXISTS ux_inward_org_idempotency
    ON Inward_Transaction (Organization_Id, Idempotency_Key)
    WHERE Idempotency_Key IS NOT NULL;

CREATE UNIQUE INDEX IF NOT EXISTS ux_receipt_org_idempotency
    ON Warehouse_Receipt (Organization_Id, Idempotency_Key)
    WHERE Idempotency_Key IS NOT NULL;

CREATE UNIQUE INDEX IF NOT EXISTS ux_outward_org_idempotency
    ON Outward_Transaction (Organization_Id, Idempotency_Key)
    WHERE Idempotency_Key IS NOT NULL;

CREATE UNIQUE INDEX IF NOT EXISTS ux_payment_org_idempotency
    ON Payment_Transaction (Organization_Id, Idempotency_Key)
    WHERE Idempotency_Key IS NOT NULL;

-- Prevent duplicate active weighment stages (e.g., two active GROSS slips for same inward)
CREATE UNIQUE INDEX IF NOT EXISTS ux_weighment_active_stage
    ON Inward_Weighment (Organization_Id, Inward_Id, Weighment_Stage)
    WHERE Is_Cancelled = FALSE AND Weighment_Stage IN ('GROSS', 'TARE', 'NET_FINAL');

-- Prevent duplicate active gate passes for the same inward or outward transaction
CREATE UNIQUE INDEX IF NOT EXISTS ux_gatepass_active_inward
    ON Gate_Pass (Organization_Id, Inward_Id)
    WHERE Is_Cancelled = FALSE AND Inward_Id IS NOT NULL;

CREATE UNIQUE INDEX IF NOT EXISTS ux_gatepass_active_outward
    ON Gate_Pass (Organization_Id, Outward_Id)
    WHERE Is_Cancelled = FALSE AND Outward_Id IS NOT NULL;

-- Prevent duplicate non-cancelled storage charge period for same lot & charge type
CREATE UNIQUE INDEX IF NOT EXISTS ux_charge_active_period
    ON Storage_Charges (Organization_Id, Lot_Id, Charge_Type, Billing_From, Billing_To)
    WHERE Is_Cancelled = FALSE;

-- Prevent duplicate non-cancelled payment reference numbers (UTR / Cheque / DD)
CREATE UNIQUE INDEX IF NOT EXISTS ux_payment_active_ref
    ON Payment_Transaction (Organization_Id, Payment_Mode, Reference_No)
    WHERE Is_Cancelled = FALSE AND Reference_No IS NOT NULL;

-- Optional: prevent duplicate GSTIN per organization for traders (when supplied)
CREATE UNIQUE INDEX IF NOT EXISTS ux_trader_org_gstin
    ON Trader_Master (Organization_Id, GSTIN)
    WHERE GSTIN IS NOT NULL;

-- =============================================================================
-- PART 2: PERFORMANCE INDEXES (Organization_Id-Leading Multi-Tenant Indexes)
-- =============================================================================

-- Masters
CREATE INDEX IF NOT EXISTS ix_user_org_role        ON User_Master (Organization_Id, Role_Id) WHERE Is_Active = TRUE;
CREATE INDEX IF NOT EXISTS ix_warehouse_org_active ON Warehouse_Master (Organization_Id, Is_Active);
CREATE INDEX IF NOT EXISTS ix_godown_org_wh        ON Godown_Master (Organization_Id, Warehouse_Id, Is_Active);
CREATE INDEX IF NOT EXISTS ix_stack_org_gd_status  ON Stack_Master (Organization_Id, Godown_Id, Stack_Status);
CREATE INDEX IF NOT EXISTS ix_trader_org_name      ON Trader_Master (Organization_Id, Business_Name);
CREATE INDEX IF NOT EXISTS ix_trader_org_mobile    ON Trader_Master (Organization_Id, Mobile_No);
CREATE INDEX IF NOT EXISTS ix_grain_org_active     ON Grain_Master (Organization_Id, Is_Active);

-- Inward, Weighment & Quality
CREATE INDEX IF NOT EXISTS ix_inward_org_date      ON Inward_Transaction (Organization_Id, Inward_Date DESC);
CREATE INDEX IF NOT EXISTS ix_inward_org_trader    ON Inward_Transaction (Organization_Id, Trader_Id, Inward_Status);
CREATE INDEX IF NOT EXISTS ix_inward_org_vehicle   ON Inward_Transaction (Organization_Id, Vehicle_No);
CREATE INDEX IF NOT EXISTS ix_inward_org_approval  ON Inward_Transaction (Organization_Id, Approval_Status) WHERE Is_Cancelled = FALSE;
CREATE INDEX IF NOT EXISTS ix_weighment_org_inward ON Inward_Weighment (Organization_Id, Inward_Id);
CREATE INDEX IF NOT EXISTS ix_qtest_org_inward     ON Quality_Test (Organization_Id, Inward_Id);
CREATE INDEX IF NOT EXISTS ix_qtest_org_lot        ON Quality_Test (Organization_Id, Lot_Id) WHERE Lot_Id IS NOT NULL;

-- Lots & Stack Allocations
CREATE INDEX IF NOT EXISTS ix_lot_org_inward       ON Lot_Master (Organization_Id, Inward_Id);
CREATE INDEX IF NOT EXISTS ix_lot_org_trader_grain ON Lot_Master (Organization_Id, Trader_Id, Grain_Id, Lot_Status);
CREATE INDEX IF NOT EXISTS ix_lot_org_wh_status    ON Lot_Master (Organization_Id, Warehouse_Id, Lot_Status) WHERE Is_Cancelled = FALSE;
CREATE INDEX IF NOT EXISTS ix_alloc_org_lot        ON Lot_Allocation (Organization_Id, Lot_Id, Allocation_Status);
CREATE INDEX IF NOT EXISTS ix_alloc_org_stack      ON Lot_Allocation (Organization_Id, Stack_Id, Allocation_Status) WHERE Is_Cancelled = FALSE;

-- Receipts
CREATE INDEX IF NOT EXISTS ix_receipt_org_date     ON Warehouse_Receipt (Organization_Id, Receipt_Date DESC);
CREATE INDEX IF NOT EXISTS ix_receipt_org_trader   ON Warehouse_Receipt (Organization_Id, Trader_Id, Receipt_Status);
CREATE INDEX IF NOT EXISTS ix_receipt_org_pledge   ON Warehouse_Receipt (Organization_Id, Pledge_Status) WHERE Is_Cancelled = FALSE;
CREATE INDEX IF NOT EXISTS ix_rcpt_det_org_lot     ON Receipt_Detail (Organization_Id, Lot_Id);

-- Outward & Gate Pass
CREATE INDEX IF NOT EXISTS ix_outward_org_date     ON Outward_Transaction (Organization_Id, Outward_Date DESC);
CREATE INDEX IF NOT EXISTS ix_outward_org_trader   ON Outward_Transaction (Organization_Id, Trader_Id, Outward_Status);
CREATE INDEX IF NOT EXISTS ix_outward_org_receipt  ON Outward_Transaction (Organization_Id, Receipt_Id) WHERE Receipt_Id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_out_det_org_lot      ON Outward_Detail (Organization_Id, Lot_Id);
CREATE INDEX IF NOT EXISTS ix_out_det_org_stack    ON Outward_Detail (Organization_Id, Stack_Id);
CREATE INDEX IF NOT EXISTS ix_gatepass_org_type    ON Gate_Pass (Organization_Id, Gate_Pass_Type, Gate_Pass_Status);
CREATE INDEX IF NOT EXISTS ix_gatepass_org_vehicle ON Gate_Pass (Organization_Id, Vehicle_No);

-- Ledgers & Billing
CREATE INDEX IF NOT EXISTS ix_stk_ledger_org_lot_dt    ON Stock_Ledger (Organization_Id, Lot_Id, Movement_Date DESC);
CREATE INDEX IF NOT EXISTS ix_stk_ledger_org_stack_dt  ON Stock_Ledger (Organization_Id, Stack_Id, Movement_Date DESC);
CREATE INDEX IF NOT EXISTS ix_stk_ledger_org_grain_dt  ON Stock_Ledger (Organization_Id, Grain_Id, Movement_Date DESC);
CREATE INDEX IF NOT EXISTS ix_charge_org_trader_status ON Storage_Charges (Organization_Id, Trader_Id, Charge_Status) WHERE Is_Cancelled = FALSE;
CREATE INDEX IF NOT EXISTS ix_charge_org_lot           ON Storage_Charges (Organization_Id, Lot_Id);
CREATE INDEX IF NOT EXISTS ix_charge_org_due_date      ON Storage_Charges (Organization_Id, Due_Date) WHERE Charge_Status IN ('BILLED', 'PARTIAL_PAID') AND Is_Cancelled = FALSE;
CREATE INDEX IF NOT EXISTS ix_payment_org_trader_dt    ON Payment_Transaction (Organization_Id, Trader_Id, Payment_Date DESC);
CREATE INDEX IF NOT EXISTS ix_payment_org_charge       ON Payment_Transaction (Organization_Id, Charge_Id) WHERE Charge_Id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_trader_ledger_org_tr_dt  ON Trader_Ledger (Organization_Id, Trader_Id, Entry_Date DESC);

-- =============================================================================
-- PART 3: AUTOMATIC Modified_On TRIGGERS
-- =============================================================================
DO $$
DECLARE
    tbl TEXT;
    mutable_tables TEXT[] := ARRAY[
        'organization_master',
        'role_master',
        'role_permission',
        'user_master',
        'unit_master',
        'warehouse_master',
        'godown_master',
        'stack_master',
        'trader_master',
        'grain_master',
        'inward_transaction',
        'inward_weighment',
        'lot_master',
        'quality_test',
        'lot_allocation',
        'warehouse_receipt',
        'receipt_detail',
        'outward_transaction',
        'outward_detail',
        'gate_pass',
        'storage_charges',
        'payment_transaction'
    ];
BEGIN
    FOREACH tbl IN ARRAY mutable_tables LOOP
        EXECUTE format('DROP TRIGGER IF EXISTS trg_%I_set_modified_on ON %I;', tbl, tbl);
        EXECUTE format(
            'CREATE TRIGGER trg_%I_set_modified_on BEFORE UPDATE ON %I FOR EACH ROW EXECUTE FUNCTION fn_set_modified_on();',
            tbl, tbl
        );
    END LOOP;
END;
$$;

-- =============================================================================
-- PART 4: APPEND-ONLY IMMUTABILITY TRIGGERS FOR LEDGER TABLES
-- =============================================================================
DROP TRIGGER IF EXISTS trg_stock_ledger_immutable ON Stock_Ledger;
CREATE TRIGGER trg_stock_ledger_immutable
    BEFORE UPDATE OR DELETE ON Stock_Ledger
    FOR EACH ROW EXECUTE FUNCTION fn_prevent_ledger_mutation();

DROP TRIGGER IF EXISTS trg_trader_ledger_immutable ON Trader_Ledger;
CREATE TRIGGER trg_trader_ledger_immutable
    BEFORE UPDATE OR DELETE ON Trader_Ledger
    FOR EACH ROW EXECUTE FUNCTION fn_prevent_ledger_mutation();
