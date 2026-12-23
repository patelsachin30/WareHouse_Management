-- =============================================================================
-- GrainStock Pro - 005: Development Seed Data
-- Target: PostgreSQL 15+ (Run ONCE on a fresh development database)
--
-- DEV CREDENTIALS (BCrypt hashed via pgcrypto — NEVER plain text in DB):
--   Org 1 (Malwa Agro Warehousing): admin@malwaagro.dev / DevAdmin@123
--                                   operator@malwaagro.dev / DevOperator@123
--                                   accounts@malwaagro.dev / DevAccounts@123
--   Org 2 (Deccan Grain Storage)  : admin@deccangrain.dev / DevAdmin@123
--
-- Note: For Trader_Ledger Source_Type = 'OPENING', Source_Id stores Trader_Id
--       so each trader can have its own unique opening entry per organization.
-- =============================================================================

BEGIN;

-- -----------------------------------------------------------------------------
-- 1. Organizations (2 Tenants to verify Organization_Id data isolation)
-- -----------------------------------------------------------------------------
INSERT INTO Organization_Master (
    Organization_Id, Organization_Code, Organization_Name, Legal_Name,
    GSTIN, PAN, WDRA_License_No, Email, Phone,
    Address_Line1, City, State, Pincode, Subscription_Plan, Subscription_Status, Max_Warehouses
) VALUES
(
    1, 'MALWA-AGRO', 'Malwa Agro Warehousing', 'Malwa Agro Warehousing Pvt. Ltd.',
    '23AABCM1234F1Z5', 'AABCM1234F', 'WDRA-MP-2025-0101', 'info@malwaagro.dev', '+91-9826011001',
    'Plot 14, Lasudia Mori Mandi Road', 'Indore', 'Madhya Pradesh', '452010',
    'PROFESSIONAL', 'ACTIVE', 5
),
(
    2, 'DECCAN-GRAIN', 'Deccan Grain Storage', 'Deccan Grain Storage LLP',
    '27AABCD5678G1Z9', 'AABCD5678G', 'WDRA-MH-2025-0202', 'info@deccangrain.dev', '+91-9822022002',
    'Kalamna Market Yard, Phase 2', 'Nagpur', 'Maharashtra', '440035',
    'STARTER', 'ACTIVE', 2
)
ON CONFLICT (Organization_Id) DO NOTHING;

-- -----------------------------------------------------------------------------
-- 2. Roles (Scoped per Organization)
-- -----------------------------------------------------------------------------
INSERT INTO Role_Master (Role_Id, Organization_Id, Role_Code, Role_Name, Description, Is_System_Role) VALUES
(1, 1, 'SUPER_ADMIN',     'Super Admin',     'Full access across organization settings and operations', TRUE),
(2, 1, 'WAREHOUSE_ADMIN', 'Warehouse Admin', 'Manages godowns, stacks, approvals, and receipts',       TRUE),
(3, 1, 'OPERATOR',        'Operator',        'Handles gate entry, weighment, quality, lots, outward',  TRUE),
(4, 1, 'ACCOUNTANT',      'Accountant',      'Manages storage charges, payments, and trader ledger',   TRUE),
(5, 1, 'TRADER',          'Trader',          'Read-only portal view for own deposits and receipts',    TRUE),
(6, 2, 'SUPER_ADMIN',     'Super Admin',     'Full access across organization settings and operations', TRUE),
(7, 2, 'OPERATOR',        'Operator',        'Handles daily warehouse operations',                     TRUE)
ON CONFLICT (Role_Id) DO NOTHING;

-- -----------------------------------------------------------------------------
-- 3. Role Permissions (Org 1 sample RBAC matrix)
-- -----------------------------------------------------------------------------
INSERT INTO Role_Permission (
    Organization_Id, Role_Id, Module_Code, Module_Name,
    Can_View, Can_Create, Can_Edit, Can_Delete, Can_Approve, Can_Cancel, Can_Export
) VALUES
(1, 1, 'MASTERS',    'Masters Management', TRUE, TRUE,  TRUE,  TRUE,  TRUE,  TRUE,  TRUE),
(1, 1, 'INWARD',     'Inward & Weighment', TRUE, TRUE,  TRUE,  TRUE,  TRUE,  TRUE,  TRUE),
(1, 1, 'QUALITY',    'Quality Inspection', TRUE, TRUE,  TRUE,  TRUE,  TRUE,  TRUE,  TRUE),
(1, 1, 'LOTS',       'Lots & Allocation',  TRUE, TRUE,  TRUE,  TRUE,  TRUE,  TRUE,  TRUE),
(1, 1, 'RECEIPTS',   'Warehouse Receipts', TRUE, TRUE,  TRUE,  TRUE,  TRUE,  TRUE,  TRUE),
(1, 1, 'OUTWARD',    'Outward & Release',  TRUE, TRUE,  TRUE,  TRUE,  TRUE,  TRUE,  TRUE),
(1, 1, 'BILLING',    'Charges & Payments', TRUE, TRUE,  TRUE,  TRUE,  TRUE,  TRUE,  TRUE),
(1, 2, 'INWARD',     'Inward & Weighment', TRUE, TRUE,  TRUE,  FALSE, TRUE,  TRUE,  TRUE),
(1, 2, 'RECEIPTS',   'Warehouse Receipts', TRUE, TRUE,  TRUE,  FALSE, TRUE,  TRUE,  TRUE),
(1, 2, 'OUTWARD',    'Outward & Release',  TRUE, TRUE,  TRUE,  FALSE, TRUE,  TRUE,  TRUE),
(1, 3, 'INWARD',     'Inward & Weighment', TRUE, TRUE,  TRUE,  FALSE, FALSE, FALSE, TRUE),
(1, 3, 'QUALITY',    'Quality Inspection', TRUE, TRUE,  TRUE,  FALSE, FALSE, FALSE, TRUE),
(1, 3, 'LOTS',       'Lots & Allocation',  TRUE, TRUE,  TRUE,  FALSE, FALSE, FALSE, FALSE),
(1, 3, 'OUTWARD',    'Outward & Release',  TRUE, TRUE,  FALSE, FALSE, FALSE, FALSE, FALSE),
(1, 4, 'BILLING',    'Charges & Payments', TRUE, TRUE,  TRUE,  FALSE, TRUE,  FALSE, TRUE),
(1, 5, 'RECEIPTS',   'Warehouse Receipts', TRUE, FALSE, FALSE, FALSE, FALSE, FALSE, TRUE)
ON CONFLICT (Organization_Id, Role_Id, Module_Code) DO NOTHING;

-- -----------------------------------------------------------------------------
-- 4. Users (BCrypt hashed passwords via pgcrypto)
-- -----------------------------------------------------------------------------
INSERT INTO User_Master (
    User_Id, Organization_Id, Role_Id, Username, Email, Mobile_No, Full_Name,
    Password_Hash, Password_Changed_On, Is_Email_Verified, Is_Active
) VALUES
(1, 1, 1, 'malwa_admin',    'admin@malwaagro.dev',     '+91-9826011001', 'Rajesh Sharma',   crypt('DevAdmin@123',    gen_salt('bf', 10)), NOW(), TRUE, TRUE),
(2, 1, 3, 'malwa_operator', 'operator@malwaagro.dev',  '+91-9826011002', 'Suresh Patel',    crypt('DevOperator@123', gen_salt('bf', 10)), NOW(), TRUE, TRUE),
(3, 1, 4, 'malwa_accounts', 'accounts@malwaagro.dev',  '+91-9826011003', 'Priya Verma',     crypt('DevAccounts@123', gen_salt('bf', 10)), NOW(), TRUE, TRUE),
(4, 2, 6, 'deccan_admin',   'admin@deccangrain.dev',   '+91-9822022002', 'Vikram Deshmukh', crypt('DevAdmin@123',    gen_salt('bf', 10)), NOW(), TRUE, TRUE)
ON CONFLICT (User_Id) DO NOTHING;

-- -----------------------------------------------------------------------------
-- 5. Units of Measure
-- -----------------------------------------------------------------------------
INSERT INTO Unit_Master (
    Unit_Id, Organization_Id, Unit_Code, Unit_Name, Unit_Category, Base_Factor_Kg, Decimal_Places, Is_Base_Unit, Created_By
) VALUES
(1, 1, 'KG',     'Kilogram',          'WEIGHT', 1.000,    3, TRUE,  1),
(2, 1, 'QTL',    'Quintal (100 Kg)',  'WEIGHT', 100.000,  3, FALSE, 1),
(3, 1, 'MT',     'Metric Ton (1000)', 'WEIGHT', 1000.000, 3, FALSE, 1),
(4, 1, 'BAG50',  '50 Kg Bag',         'WEIGHT', 50.000,   0, FALSE, 1),
(5, 1, 'BAG100', '100 Kg Bag',        'WEIGHT', 100.000,  0, FALSE, 1),
(6, 2, 'KG',     'Kilogram',          'WEIGHT', 1.000,    3, TRUE,  4),
(7, 2, 'QTL',    'Quintal (100 Kg)',  'WEIGHT', 100.000,  3, FALSE, 4)
ON CONFLICT (Unit_Id) DO NOTHING;

-- -----------------------------------------------------------------------------
-- 6. Grain Master (Wheat, Chana, Soybean, Paddy, Maize, Mustard)
-- -----------------------------------------------------------------------------
INSERT INTO Grain_Master (
    Grain_Id, Organization_Id, Grain_Code, Grain_Name, Variety_Name, HSN_Code,
    Default_Unit_Id, Standard_Bag_Weight, Max_Allowed_Moisture_Pct,
    Max_Foreign_Matter_Pct, Max_Damaged_Grain_Pct, Default_Monthly_Rate, GST_Pct, Shelf_Life_Days, Created_By
) VALUES
(1, 1, 'WHT', 'Wheat',   'Sharbati', '1001', 2, 50.000, 12.00, 1.50, 2.00, 18.00, 0.00, 365, 1),
(2, 1, 'CHN', 'Chana',   'Desi',     '0713', 2, 50.000, 12.00, 1.50, 2.50, 20.00, 0.00, 365, 1),
(3, 1, 'SOY', 'Soybean', 'JS-335',   '1201', 2, 50.000, 12.00, 2.00, 2.00, 22.00, 0.00, 300, 1),
(4, 1, 'PDY', 'Paddy',   'Basmati',  '1006', 2, 40.000, 14.00, 2.00, 3.00, 16.00, 0.00, 365, 1),
(5, 1, 'MZE', 'Maize',   'Yellow',   '1005', 2, 50.000, 14.00, 1.50, 2.50, 15.00, 0.00, 270, 1),
(6, 1, 'MST', 'Mustard', 'Black',    '1207', 2, 50.000, 8.00,  2.00, 1.50, 24.00, 0.00, 365, 1),
(7, 2, 'WHT', 'Wheat',   'Lokwan',   '1001', 7, 50.000, 12.00, 1.50, 2.00, 19.00, 0.00, 365, 4),
(8, 2, 'SOY', 'Soybean', 'Yellow',   '1201', 7, 50.000, 12.00, 2.00, 2.00, 21.00, 0.00, 300, 4)
ON CONFLICT (Grain_Id) DO NOTHING;

-- -----------------------------------------------------------------------------
-- 7. Warehouses, Godowns & Stacks
-- -----------------------------------------------------------------------------
INSERT INTO Warehouse_Master (
    Warehouse_Id, Organization_Id, Warehouse_Code, Warehouse_Name, WDRA_Reg_No,
    License_Valid_Till, Manager_User_Id, Contact_Phone, Address_Line1,
    City, District, State, Pincode, Total_Capacity, Capacity_Unit_Id, Created_By
) VALUES
(1, 1, 'WH-IND-01', 'Indore Main Depot',    'WDRA-MP-0101-A', '2028-03-31', 1, '+91-9826011010', 'AB Road, Manglia',         'Indore', 'Indore', 'Madhya Pradesh', '453771', 50000.000, 2, 1),
(2, 2, 'WH-NGP-01', 'Nagpur Kalamna Depot', 'WDRA-MH-0202-A', '2028-03-31', 4, '+91-9822022010', 'Kalamna Yard, Gate No. 4', 'Nagpur', 'Nagpur', 'Maharashtra',    '440035', 25000.000, 7, 4)
ON CONFLICT (Warehouse_Id) DO NOTHING;

-- Godown Occupied_Capacity reflects active sample allocations below (Lot 1 remaining 300 QTL + Lot 2 remaining 150 QTL = 450 QTL)
INSERT INTO Godown_Master (
    Godown_Id, Organization_Id, Warehouse_Id, Godown_Code, Godown_Name, Godown_Type,
    Length_Ft, Width_Ft, Height_Ft, Total_Capacity, Occupied_Capacity, Capacity_Unit_Id, Is_Fumigated, Created_By
) VALUES
(1, 1, 1, 'GD-A', 'Godown A (North)', 'COVERED', 150.000, 60.000, 22.000, 25000.000, 450.000, 2, TRUE,  1),
(2, 1, 1, 'GD-B', 'Godown B (South)', 'COVERED', 150.000, 60.000, 22.000, 25000.000, 0.000,   2, FALSE, 1),
(3, 2, 2, 'GD-1', 'Godown 1',         'COVERED', 120.000, 50.000, 20.000, 25000.000, 0.000,   7, FALSE, 4)
ON CONFLICT (Godown_Id) DO NOTHING;

-- Stacks (using Unit QTL; Max_Weight 2000 QTL, Current reflects sample outward deduction)
INSERT INTO Stack_Master (
    Stack_Id, Organization_Id, Warehouse_Id, Godown_Id, Stack_Code, Stack_Name,
    Row_No, Column_No, Max_Bags, Max_Weight, Current_Bags, Current_Weight, Capacity_Unit_Id, Stack_Status, Created_By
) VALUES
(1, 1, 1, 1, 'A-S01', 'Stack A-01', 'R1', 'C1', 4000, 2000.000, 300, 150.000, 2, 'PARTIAL', 1),
(2, 1, 1, 1, 'A-S02', 'Stack A-02', 'R1', 'C2', 4000, 2000.000, 300, 150.000, 2, 'PARTIAL', 1),
(3, 1, 1, 1, 'A-S03', 'Stack A-03', 'R2', 'C1', 4000, 2000.000, 300, 150.000, 2, 'PARTIAL', 1),
(4, 1, 1, 2, 'B-S01', 'Stack B-01', 'R1', 'C1', 4000, 2000.000, 0,   0.000,   2, 'EMPTY',   1),
(5, 2, 2, 3, '1-S01', 'Stack 1-01', 'R1', 'C1', 3000, 1500.000, 0,   0.000,   7, 'EMPTY',   4)
ON CONFLICT (Stack_Id) DO NOTHING;

-- -----------------------------------------------------------------------------
-- 8. Traders
-- -----------------------------------------------------------------------------
INSERT INTO Trader_Master (
    Trader_Id, Organization_Id, Trader_Code, Trader_Type, Business_Name, Contact_Person,
    Mobile_No, Email, GSTIN, PAN, Mandi_License_No, Address_Line1, City, State, Pincode,
    Credit_Limit, Opening_Balance, Current_Balance, KYC_Status, Approval_Status, Approved_By, Approved_On, Created_By
) VALUES
(1, 1, 'TRD-001', 'TRADER', 'Shree Ganesh Trading Co.', 'Mahesh Agarwal', '+91-9826100001', 'ganesh@example.com', '23AAAFG1111A1Z1', 'AAAFG1111A', 'MP-IND-4501', 'Chhawni Grain Mandi', 'Indore', 'Madhya Pradesh', '452001', 500000.00, 0.00, 4600.00, 'VERIFIED', 'APPROVED', 1, NOW(), 1),
(2, 1, 'TRD-002', 'FPO',    'Narmada Kisan FPO',        'Anil Patidar',   '+91-9826100002', 'narmada@example.com', '23AAAFN2222B1Z2', 'AAAFN2222B', 'MP-IND-4502', 'Sanwer Road',         'Indore', 'Madhya Pradesh', '452015', 300000.00, 0.00, 0.00,    'VERIFIED', 'APPROVED', 1, NOW(), 1),
(3, 2, 'TRD-001', 'TRADER', 'Vidarbha Agro Traders',    'Sandeep Joshi',  '+91-9822100001', 'vidarbha@example.com', '27AAAFV3333C1Z3', 'AAAFV3333C', 'MH-NGP-7701', 'Kalamna Yard',        'Nagpur', 'Maharashtra',    '440035', 250000.00, 0.00, 0.00,    'VERIFIED', 'APPROVED', 4, NOW(), 4)
ON CONFLICT (Trader_Id) DO NOTHING;

-- -----------------------------------------------------------------------------
-- 9. Sample End-to-End Transaction Workflow (Org 1 — Wheat Deposit -> 2 Lots -> Multi-Stack -> 1 Receipt -> Partial Outward)
-- -----------------------------------------------------------------------------

-- Inward Transaction: 1200 bags / 600.000 QTL Wheat delivered by Shree Ganesh Trading Co.
INSERT INTO Inward_Transaction (
    Inward_Id, Organization_Id, Inward_No, Inward_Date, Warehouse_Id, Trader_Id, Grain_Id, Unit_Id,
    Vehicle_No, Vehicle_Type, Driver_Name, Driver_Mobile, Challan_No, Challan_Date,
    Declared_Bags, Declared_Weight, Actual_Bags, Actual_Net_Weight,
    Gate_In_Time, Gate_Out_Time, Inward_Status, Approval_Status, Approved_By, Approved_On,
    Idempotency_Key, Created_By
) VALUES (
    1, 1, 'INW-2026-0001', '2026-12-01', 1, 1, 1, 2,
    'MP09HG4521', '12-Wheeler Truck', 'Ramesh Yadav', '+91-9826999001', 'CH-1042', '2026-12-01',
    1200, 600.000, 1200, 600.000,
    '2026-12-01 09:15:00+05:30', '2026-12-01 12:30:00+05:30',
    'COMPLETED', 'APPROVED', 1, '2026-12-01 12:00:00+05:30',
    'seed-inw-2026-0001', 2
) ON CONFLICT (Inward_Id) DO NOTHING;

-- Weighment slips (GROSS, TARE, NET_FINAL)
INSERT INTO Inward_Weighment (
    Weighment_Id, Organization_Id, Slip_No, Inward_Id, Weighment_Stage,
    Weighbridge_Name, Weighbridge_Ticket_No, Gross_Weight, Tare_Weight,
    Bag_Count, Gunny_Tare_Weight, Moisture_Deduction_Weight, Other_Deduction_Weight, Net_Weight,
    Unit_Id, Weighed_By, Weighed_On, Approval_Status, Approved_By, Approved_On, Created_By
) VALUES
(1, 1, 'WGT-2026-0001-G', 1, 'GROSS',     'WB-Main-60MT', 'TKT-9001', 725.500, 0.000,   1200, 0.000, 0.000, 0.000, 725.500, 2, 2, '2026-12-01 09:30:00+05:30', 'APPROVED', 1, '2026-12-01 10:00:00+05:30', 2),
(2, 1, 'WGT-2026-0001-T', 1, 'TARE',      'WB-Main-60MT', 'TKT-9002', 0.000,   119.500, 1200, 6.000, 0.000, 0.000, 0.000,   2, 2, '2026-12-01 10:45:00+05:30', 'APPROVED', 1, '2026-12-01 11:00:00+05:30', 2),
(3, 1, 'WGT-2026-0001-N', 1, 'NET_FINAL', 'WB-Main-60MT', 'TKT-9003', 725.500, 119.500, 1200, 6.000, 0.000, 0.000, 600.000, 2, 2, '2026-12-01 10:50:00+05:30', 'APPROVED', 1, '2026-12-01 11:00:00+05:30', 2)
ON CONFLICT (Weighment_Id) DO NOTHING;

-- One Inward generates TWO Lots (Lot 1: 800 bags / 400 QTL, Lot 2: 400 bags / 200 QTL)
-- After partial Outward (Lot 1 released 100 bags / 50 QTL, Lot 2 released 100 bags / 50 QTL):
--   Wait: Lot 1 initially 400 QTL, released 100 QTL -> 300 QTL available (600 bags)
--         Lot 2 initially 200 QTL, released  50 QTL -> 150 QTL available (300 bags)
INSERT INTO Lot_Master (
    Lot_Id, Organization_Id, Lot_No, Inward_Id, Warehouse_Id, Trader_Id, Grain_Id, Unit_Id,
    Crop_Year, Grade_Code, Bag_Type, Moisture_Pct,
    Initial_Bags, Initial_Weight, Net_Dry_Weight,
    Allocated_Bags, Allocated_Weight,
    Released_Bags, Released_Weight, Shrinkage_Weight,
    Available_Bags, Available_Weight,
    Monthly_Storage_Rate, Declared_Rate_Per_Unit, Deposit_Date,
    Lot_Status, Approval_Status, Approved_By, Approved_On, Created_By
) VALUES
(1, 1, 'LOT-IND-2026-0001', 1, 1, 1, 1, 2, '2026-27', 'GRADE_A', 'JUTE_50KG', 11.20, 800, 400.000, 400.000, 800, 400.000, 200, 100.000, 0.000, 600, 300.000, 18.00, 2650.00, '2026-12-01', 'PARTIAL_RELEASE', 'APPROVED', 1, '2026-12-01 11:30:00+05:30', 2),
(2, 1, 'LOT-IND-2026-0002', 1, 1, 1, 1, 2, '2026-27', 'FAQ',     'JUTE_50KG', 11.80, 400, 200.000, 200.000, 400, 200.000, 100,  50.000, 0.000, 300, 150.000, 18.00, 2500.00, '2026-12-01', 'PARTIAL_RELEASE', 'APPROVED', 1, '2026-12-01 11:30:00+05:30', 2)
ON CONFLICT (Lot_Id) DO NOTHING;

-- Quality Tests for each Lot
INSERT INTO Quality_Test (
    Quality_Test_Id, Organization_Id, Test_No, Inward_Id, Lot_Id, Grain_Id,
    Sample_Code, Sample_Weight, Unit_Id, Moisture_Pct, Foreign_Matter_Pct,
    Damaged_Grain_Pct, Broken_Grain_Pct, Weevilled_Grain_Pct, Shrivelled_Pct,
    Odour_Status, Live_Infestation, Grade_Code, Test_Result,
    Tested_By, Tested_On, Approval_Status, Approved_By, Approved_On, Created_By
) VALUES
(1, 1, 'QT-2026-0001', 1, 1, 1, 'SMP-001', 0.010, 2, 11.20, 0.80, 1.00, 1.20, 0.00, 0.50, 'NORMAL', FALSE, 'GRADE_A', 'PASS', 2, '2026-12-01 10:15:00+05:30', 'APPROVED', 1, '2026-12-01 10:30:00+05:30', 2),
(2, 1, 'QT-2026-0002', 1, 2, 1, 'SMP-002', 0.010, 2, 11.80, 1.20, 1.40, 1.60, 0.00, 0.90, 'NORMAL', FALSE, 'FAQ',     'PASS', 2, '2026-12-01 10:25:00+05:30', 'APPROVED', 1, '2026-12-01 10:30:00+05:30', 2)
ON CONFLICT (Quality_Test_Id) DO NOTHING;

-- One Lot allocated across MULTIPLE Stacks:
--   Lot 1 (800 bags / 400 QTL) -> Stack A-01 (500 bags / 250 QTL, released 200 bags / 100 QTL -> 300/150 left)
--                              -> Stack A-02 (300 bags / 150 QTL, released   0 bags /   0 QTL -> 300/150 left)
--   Lot 2 (400 bags / 200 QTL) -> Stack A-03 (400 bags / 200 QTL, released 100 bags /  50 QTL -> 300/150 left)
INSERT INTO Lot_Allocation (
    Allocation_Id, Organization_Id, Lot_Id, Warehouse_Id, Godown_Id, Stack_Id, Allocation_Seq, Unit_Id,
    Allocated_Bags, Allocated_Weight, Released_Bags, Released_Weight, Available_Bags, Available_Weight,
    Allocation_Date, Allocation_Status, Approval_Status, Approved_By, Approved_On, Created_By
) VALUES
(1, 1, 1, 1, 1, 1, 1, 2, 500, 250.000, 200, 100.000, 300, 150.000, '2026-12-01', 'PARTIAL', 'APPROVED', 1, '2026-12-01 11:45:00+05:30', 2),
(2, 1, 1, 1, 1, 2, 2, 2, 300, 150.000, 0,   0.000,   300, 150.000, '2026-12-01', 'ACTIVE',  'APPROVED', 1, '2026-12-01 11:45:00+05:30', 2),
(3, 1, 2, 1, 1, 3, 1, 2, 400, 200.000, 100, 50.000,  300, 150.000, '2026-12-01', 'PARTIAL', 'APPROVED', 1, '2026-12-01 11:45:00+05:30', 2)
ON CONFLICT (Allocation_Id) DO NOTHING;

-- One Warehouse Receipt containing TWO Lots (Total 1200 bags / 600 QTL)
INSERT INTO Warehouse_Receipt (
    Receipt_Id, Organization_Id, Receipt_No, Receipt_Date, Receipt_Type,
    Warehouse_Id, Trader_Id, Valid_From, Valid_Until,
    Total_Lots, Total_Bags, Total_Weight, Unit_Id,
    Declared_Value, Insured_Value, Pledge_Status,
    Receipt_Status, Approval_Status, Approved_By, Approved_On,
    Idempotency_Key, Created_By
) VALUES (
    1, 1, 'WR-IND-2026-0001', '2026-12-01', 'NON_NEGOTIABLE',
    1, 1, '2026-12-01', '2027-05-31',
    2, 1200, 600.000, 2,
    1560000.00, 1560000.00, 'UNPLEDGED',
    'PARTIAL_RELEASED', 'APPROVED', 1, '2026-12-01 12:15:00+05:30',
    'seed-wr-2026-0001', 2
) ON CONFLICT (Receipt_Id) DO NOTHING;

INSERT INTO Receipt_Detail (
    Receipt_Detail_Id, Organization_Id, Receipt_Id, Lot_Id, Grain_Id, Unit_Id, Grade_Code,
    Receipt_Bags, Receipt_Weight, Released_Bags, Released_Weight,
    Storage_Rate_Per_Unit, Assessed_Value, Line_Status, Created_By
) VALUES
(1, 1, 1, 1, 1, 2, 'GRADE_A', 800, 400.000, 200, 100.000, 18.00, 1060000.00, 'PARTIAL_RELEASED', 2),
(2, 1, 1, 2, 1, 2, 'FAQ',     400, 200.000, 100,  50.000, 18.00,  500000.00, 'PARTIAL_RELEASED', 2)
ON CONFLICT (Receipt_Detail_Id) DO NOTHING;

-- One Outward Transaction releasing MULTIPLE Lots (Partial Release: 300 bags / 150 QTL)
INSERT INTO Outward_Transaction (
    Outward_Id, Organization_Id, Outward_No, Outward_Date, Warehouse_Id, Trader_Id, Receipt_Id,
    Release_Type, Delivery_Order_No, Authorized_Person, Vehicle_No, Driver_Name, Driver_Mobile,
    Total_Bags, Total_Gross_Weight, Total_Tare_Weight, Total_Net_Weight, Unit_Id,
    Outward_Status, Approval_Status, Approved_By, Approved_On, Idempotency_Key, Created_By
) VALUES (
    1, 1, 'OUT-2026-0001', '2026-12-15', 1, 1, 1,
    'PARTIAL', 'DO-2026-088', 'Mahesh Agarwal', 'MP09AB7788', 'Mohan Singh', '+91-9826888001',
    300, 232.000, 82.000, 150.000, 2,
    'DISPATCHED', 'APPROVED', 1, '2026-12-15 10:00:00+05:30', 'seed-out-2026-0001', 2
) ON CONFLICT (Outward_Id) DO NOTHING;

INSERT INTO Outward_Detail (
    Outward_Detail_Id, Organization_Id, Outward_Id, Lot_Id, Allocation_Id,
    Warehouse_Id, Godown_Id, Stack_Id, Grain_Id, Unit_Id,
    Requested_Bags, Released_Bags, Requested_Weight, Released_Weight, Shrinkage_Weight,
    Line_Status, Created_By
) VALUES
(1, 1, 1, 1, 1, 1, 1, 1, 1, 2, 200, 200, 100.000, 100.000, 0.000, 'DISPATCHED', 2),
(2, 1, 1, 2, 3, 1, 1, 3, 1, 2, 100, 100,  50.000,  50.000, 0.000, 'DISPATCHED', 2)
ON CONFLICT (Outward_Detail_Id) DO NOTHING;

-- Gate Passes (Inward & Outward)
INSERT INTO Gate_Pass (
    Gate_Pass_Id, Organization_Id, Gate_Pass_No, Gate_Pass_Type, Inward_Id, Outward_Id,
    Warehouse_Id, Vehicle_No, Driver_Name, Driver_Mobile, Total_Bags, Total_Weight, Unit_Id,
    Issued_On, Gate_In_Time, Gate_Out_Time, Security_Guard_Name, Gate_Pass_Status, Approval_Status, Approved_By, Approved_On, Created_By
) VALUES
(1, 1, 'GP-IN-2026-0001',  'INWARD',  1,    NULL, 1, 'MP09HG4521', 'Ramesh Yadav', '+91-9826999001', 1200, 600.000, 2, '2026-12-01 09:10:00+05:30', '2026-12-01 09:15:00+05:30', '2026-12-01 12:30:00+05:30', 'Kailash Tiwari', 'EXITED', 'APPROVED', 1, '2026-12-01 09:10:00+05:30', 2),
(2, 1, 'GP-OUT-2026-0001', 'OUTWARD', NULL, 1,    1, 'MP09AB7788', 'Mohan Singh',  '+91-9826888001', 300,  150.000, 2, '2026-12-15 10:15:00+05:30', '2026-12-15 10:20:00+05:30', '2026-12-15 12:00:00+05:30', 'Kailash Tiwari', 'EXITED', 'APPROVED', 1, '2026-12-15 10:15:00+05:30', 2)
ON CONFLICT (Gate_Pass_Id) DO NOTHING;

-- Stock Ledger (Exact physical audit trail per stack & lot)
INSERT INTO Stock_Ledger (
    Stock_Ledger_Id, Organization_Id, Entry_No, Movement_Date,
    Warehouse_Id, Godown_Id, Stack_Id, Trader_Id, Grain_Id, Lot_Id, Unit_Id,
    Source_Type, Source_Id, Source_Detail_Id, Movement_Type,
    Bags_In, Bags_Out, Weight_In, Weight_Out, Balance_Bags, Balance_Weight, Remarks, Created_By
) VALUES
(1, 1, 'STL-2026-0001', '2026-12-01 11:45:00+05:30', 1, 1, 1, 1, 1, 1, 2, 'INWARD',  1, 1, 'IN',  500, 0,   250.000, 0.000,   500, 250.000, 'Lot 1 allocation to Stack A-01', 2),
(2, 1, 'STL-2026-0002', '2026-12-01 11:45:00+05:30', 1, 1, 2, 1, 1, 1, 2, 'INWARD',  1, 2, 'IN',  300, 0,   150.000, 0.000,   300, 150.000, 'Lot 1 allocation to Stack A-02', 2),
(3, 1, 'STL-2026-0003', '2026-12-01 11:45:00+05:30', 1, 1, 3, 1, 1, 2, 2, 'INWARD',  1, 3, 'IN',  400, 0,   200.000, 0.000,   400, 200.000, 'Lot 2 allocation to Stack A-03', 2),
(4, 1, 'STL-2026-0004', '2026-12-15 11:30:00+05:30', 1, 1, 1, 1, 1, 1, 2, 'OUTWARD', 1, 1, 'OUT', 0,   200, 0.000,   100.000, 300, 150.000, 'Partial release via OUT-2026-0001', 2),
(5, 1, 'STL-2026-0005', '2026-12-15 11:30:00+05:30', 1, 1, 3, 1, 1, 2, 2, 'OUTWARD', 1, 2, 'OUT', 0,   100, 0.000,   50.000,  300, 150.000, 'Partial release via OUT-2026-0001', 2)
ON CONFLICT (Stock_Ledger_Id) DO NOTHING;

-- Storage Charges (Lot 1: 400 QTL * 18.00 = 7200.00, paid 5000.00 -> 2200.00 balance; Lot 2: 200 QTL * 18.00 = 3600.00, paid 1200.00 -> 2400.00 balance; Total balance = 4600.00 matches Trader_Master.Current_Balance!)
INSERT INTO Storage_Charges (
    Charge_Id, Organization_Id, Charge_No, Warehouse_Id, Trader_Id, Receipt_Id, Lot_Id,
    Charge_Type, Billing_From, Billing_To, Billing_Days, Billable_Weight, Unit_Id, Rate_Per_Unit,
    Base_Amount, Discount_Amount, Taxable_Amount, CGST_Pct, SGST_Pct, IGST_Pct, Tax_Amount,
    Total_Amount, Paid_Amount, Balance_Amount, Due_Date, Charge_Status, Approval_Status, Approved_By, Approved_On, Created_By
) VALUES
(1, 1, 'CHG-2026-0001', 1, 1, 1, 1, 'STORAGE', '2026-12-01', '2026-12-31', 31, 400.000, 2, 18.00, 7200.00, 0.00, 7200.00, 0.00, 0.00, 0.00, 0.00, 7200.00, 5000.00, 2200.00, '2027-01-05', 'PARTIAL_PAID', 'APPROVED', 1, '2026-12-15 09:00:00+05:30', 3),
(2, 1, 'CHG-2026-0002', 1, 1, 1, 2, 'STORAGE', '2026-12-01', '2026-12-31', 31, 200.000, 2, 18.00, 3600.00, 0.00, 3600.00, 0.00, 0.00, 0.00, 0.00, 3600.00, 1200.00, 2400.00, '2027-01-05', 'PARTIAL_PAID', 'APPROVED', 1, '2026-12-15 09:00:00+05:30', 3)
ON CONFLICT (Charge_Id) DO NOTHING;

-- Payment Transactions
INSERT INTO Payment_Transaction (
    Payment_Id, Organization_Id, Payment_No, Payment_Date, Warehouse_Id, Trader_Id, Charge_Id,
    Payment_Type, Payment_Mode, Reference_No, Bank_Name, Payment_Amount, Allocated_Amount, Unallocated_Amount,
    Payment_Status, Approval_Status, Approved_By, Approved_On, Idempotency_Key, Created_By
) VALUES
(1, 1, 'PAY-2026-0001', '2026-12-15', 1, 1, 1, 'RECEIPT', 'NEFT', 'UTR202612150001', 'HDFC Bank', 5000.00, 5000.00, 0.00, 'CLEARED', 'APPROVED', 1, '2026-12-15 09:45:00+05:30', 'seed-pay-2026-0001', 3),
(2, 1, 'PAY-2026-0002', '2026-12-15', 1, 1, 2, 'RECEIPT', 'UPI',  'UPI202612150002', 'SBI',       1200.00, 1200.00, 0.00, 'CLEARED', 'APPROVED', 1, '2026-12-15 09:50:00+05:30', 'seed-pay-2026-0002', 3)
ON CONFLICT (Payment_Id) DO NOTHING;

-- Trader Ledger (Running balance: +7200 -> +10800 -> -5000 = 5800 -> -1200 = 4600.00)
INSERT INTO Trader_Ledger (
    Trader_Ledger_Id, Organization_Id, Entry_No, Entry_Date, Warehouse_Id, Trader_Id,
    Source_Type, Source_Id, Entry_Type, Debit_Amount, Credit_Amount, Running_Balance, Narration, Created_By
) VALUES
(1, 1, 'TRL-2026-0001', '2026-12-15 09:00:00+05:30', 1, 1, 'CHARGE',  1, 'DEBIT',  7200.00, 0.00,    7200.00, 'Storage charge CHG-2026-0001 (Lot 1)', 3),
(2, 1, 'TRL-2026-0002', '2026-12-15 09:05:00+05:30', 1, 1, 'CHARGE',  2, 'DEBIT',  3600.00, 0.00,   10800.00, 'Storage charge CHG-2026-0002 (Lot 2)', 3),
(3, 1, 'TRL-2026-0003', '2026-12-15 09:45:00+05:30', 1, 1, 'PAYMENT', 1, 'CREDIT', 0.00,    5000.00,  5800.00, 'NEFT payment PAY-2026-0001',           3),
(4, 1, 'TRL-2026-0004', '2026-12-15 09:50:00+05:30', 1, 1, 'PAYMENT', 2, 'CREDIT', 0.00,    1200.00,  4600.00, 'UPI payment PAY-2026-0002',            3)
ON CONFLICT (Trader_Ledger_Id) DO NOTHING;

-- -----------------------------------------------------------------------------
-- 10. Reset IDENTITY sequences so future INSERTs start after seeded max IDs
-- -----------------------------------------------------------------------------
SELECT setval(pg_get_serial_sequence('organization_master', 'organization_id'), COALESCE((SELECT MAX(Organization_Id) FROM Organization_Master), 1), TRUE);
SELECT setval(pg_get_serial_sequence('role_master',         'role_id'),         COALESCE((SELECT MAX(Role_Id)         FROM Role_Master),         1), TRUE);
SELECT setval(pg_get_serial_sequence('role_permission',     'role_permission_id'), COALESCE((SELECT MAX(Role_Permission_Id) FROM Role_Permission), 1), TRUE);
SELECT setval(pg_get_serial_sequence('user_master',         'user_id'),         COALESCE((SELECT MAX(User_Id)         FROM User_Master),         1), TRUE);
SELECT setval(pg_get_serial_sequence('unit_master',         'unit_id'),         COALESCE((SELECT MAX(Unit_Id)         FROM Unit_Master),         1), TRUE);
SELECT setval(pg_get_serial_sequence('grain_master',        'grain_id'),        COALESCE((SELECT MAX(Grain_Id)        FROM Grain_Master),        1), TRUE);
SELECT setval(pg_get_serial_sequence('warehouse_master',    'warehouse_id'),    COALESCE((SELECT MAX(Warehouse_Id)    FROM Warehouse_Master),    1), TRUE);
SELECT setval(pg_get_serial_sequence('godown_master',       'godown_id'),       COALESCE((SELECT MAX(Godown_Id)       FROM Godown_Master),       1), TRUE);
SELECT setval(pg_get_serial_sequence('stack_master',        'stack_id'),        COALESCE((SELECT MAX(Stack_Id)        FROM Stack_Master),        1), TRUE);
SELECT setval(pg_get_serial_sequence('trader_master',       'trader_id'),       COALESCE((SELECT MAX(Trader_Id)       FROM Trader_Master),       1), TRUE);
SELECT setval(pg_get_serial_sequence('inward_transaction',  'inward_id'),       COALESCE((SELECT MAX(Inward_Id)       FROM Inward_Transaction),  1), TRUE);
SELECT setval(pg_get_serial_sequence('inward_weighment',    'weighment_id'),    COALESCE((SELECT MAX(Weighment_Id)    FROM Inward_Weighment),    1), TRUE);
SELECT setval(pg_get_serial_sequence('lot_master',          'lot_id'),          COALESCE((SELECT MAX(Lot_Id)          FROM Lot_Master),          1), TRUE);
SELECT setval(pg_get_serial_sequence('quality_test',        'quality_test_id'), COALESCE((SELECT MAX(Quality_Test_Id) FROM Quality_Test),        1), TRUE);
SELECT setval(pg_get_serial_sequence('lot_allocation',      'allocation_id'),   COALESCE((SELECT MAX(Allocation_Id)   FROM Lot_Allocation),      1), TRUE);
SELECT setval(pg_get_serial_sequence('warehouse_receipt',   'receipt_id'),      COALESCE((SELECT MAX(Receipt_Id)      FROM Warehouse_Receipt),   1), TRUE);
SELECT setval(pg_get_serial_sequence('receipt_detail',      'receipt_detail_id'), COALESCE((SELECT MAX(Receipt_Detail_Id) FROM Receipt_Detail), 1), TRUE);
SELECT setval(pg_get_serial_sequence('outward_transaction', 'outward_id'),      COALESCE((SELECT MAX(Outward_Id)      FROM Outward_Transaction), 1), TRUE);
SELECT setval(pg_get_serial_sequence('outward_detail',      'outward_detail_id'), COALESCE((SELECT MAX(Outward_Detail_Id) FROM Outward_Detail), 1), TRUE);
SELECT setval(pg_get_serial_sequence('gate_pass',           'gate_pass_id'),    COALESCE((SELECT MAX(Gate_Pass_Id)    FROM Gate_Pass),           1), TRUE);
SELECT setval(pg_get_serial_sequence('stock_ledger',        'stock_ledger_id'), COALESCE((SELECT MAX(Stock_Ledger_Id) FROM Stock_Ledger),        1), TRUE);
SELECT setval(pg_get_serial_sequence('storage_charges',     'charge_id'),       COALESCE((SELECT MAX(Charge_Id)       FROM Storage_Charges),     1), TRUE);
SELECT setval(pg_get_serial_sequence('payment_transaction', 'payment_id'),      COALESCE((SELECT MAX(Payment_Id)      FROM Payment_Transaction), 1), TRUE);
SELECT setval(pg_get_serial_sequence('trader_ledger',       'trader_ledger_id'), COALESCE((SELECT MAX(Trader_Ledger_Id) FROM Trader_Ledger),      1), TRUE);

COMMIT;
