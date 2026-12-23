# GrainStock Pro — PostgreSQL Database Design

**Target Engine:** PostgreSQL 15+ (tested design compatible with 15 / 16 / 17)
**Total Tables:** **24** (**10 Master Tables** + **14 Transaction Tables**)
**Data Access Layer:** Dapper + Npgsql (`DefaultTypeMap.MatchNamesWithUnderscores = true`)

---

## 1. Architecture & Integrity Principles

1. **Engine-Enforced Multi-Tenant Isolation (`Organization_Id`)**
   - Every tenant-scoped table stores `Organization_Id NOT NULL` and exposes `UNIQUE (Organization_Id, <Entity_PK>)`.
   - Every child table references its parent via **composite foreign keys** `(Organization_Id, Parent_Id) REFERENCES Parent (Organization_Id, Parent_Id)`. Cross-tenant data leaks are prevented directly by PostgreSQL.
2. **Strict Physical Hierarchy Foreign Keys**
   - `Stack_Master` enforces `(Organization_Id, Warehouse_Id, Godown_Id)` → `Godown_Master`.
   - `Lot_Allocation`, `Outward_Detail`, and `Stock_Ledger` enforce `(Organization_Id, Warehouse_Id, Godown_Id, Stack_Id)` → `Stack_Master`.
3. **Zero Floating-Point Arithmetic**
   - Weights, quantities, capacities, shrinkage: **`NUMERIC(18,3)`**
   - Financial amounts, rates, taxes, balances, payments: **`NUMERIC(18,2)`**
   - Percentages (moisture, foreign matter, GST): **`NUMERIC(6,2)`**
4. **Auditability, Approval & Cancellation**
   - Mutable tables include `Created_By`, `Created_On`, `Modified_By`, `Modified_On` with automatic `BEFORE UPDATE` trigger `fn_set_modified_on()`.
   - Transactional tables include `Approval_Status` (`DRAFT`, `PENDING`, `APPROVED`, `REJECTED`), `Approved_By`, `Approved_On`, `Is_Cancelled`, `Cancelled_By`, `Cancelled_On`, and `Cancellation_Reason` with `CHECK` constraints requiring reason & timestamp on cancellation.
5. **Immutable Append-Only Ledgers**
   - `Stock_Ledger` and `Trader_Ledger` are protected by `fn_prevent_ledger_mutation()` triggers blocking `UPDATE` and `DELETE` (corrections must use reversal entries).
6. **Duplicate Transaction Prevention**
   - Document numbers unique per organization (`Inward_No`, `Slip_No`, `Test_No`, `Lot_No`, `Receipt_No`, `Outward_No`, `Gate_Pass_No`, `Charge_No`, `Payment_No`, `Entry_No`).
   - Partial unique indexes on `Idempotency_Key` (inward, receipt, outward, payment).
   - Partial unique index preventing duplicate active `GROSS` / `TARE` / `NET_FINAL` weighment slips per inward.
   - Partial unique indexes preventing duplicate active `Gate_Pass` per inward/outward.
   - Unique constraints on `(Organization_Id, Receipt_Id, Lot_Id)` and `(Organization_Id, Outward_Id, Lot_Id, Allocation_Id)`.
   - Partial unique index preventing duplicate active `Storage_Charges` billing periods per lot & charge type.
   - Partial unique index preventing duplicate active UTR / Cheque / Reference numbers per payment mode.
   - Unique source-event posting constraints on `Stock_Ledger` and `Trader_Ledger`.

---

## 2. Entity-Relationship (ER) Diagram

### A. Master Data & Multi-Tenant Hierarchy

```mermaid
erDiagram
    ORGANIZATION_MASTER ||--o{ ROLE_MASTER : owns
    ROLE_MASTER ||--o{ ROLE_PERMISSION : grants
    ORGANIZATION_MASTER ||--o{ USER_MASTER : employs
    ROLE_MASTER ||--o{ USER_MASTER : assigns
    ORGANIZATION_MASTER ||--o{ UNIT_MASTER : defines
    ORGANIZATION_MASTER ||--o{ GRAIN_MASTER : catalogs
    UNIT_MASTER ||--o{ GRAIN_MASTER : default_unit
    ORGANIZATION_MASTER ||--o{ TRADER_MASTER : registers
    ORGANIZATION_MASTER ||--o{ WAREHOUSE_MASTER : operates
    UNIT_MASTER ||--o{ WAREHOUSE_MASTER : capacity_unit
    USER_MASTER ||--o{ WAREHOUSE_MASTER : manages
    WAREHOUSE_MASTER ||--o{ GODOWN_MASTER : contains
    GODOWN_MASTER ||--o{ STACK_MASTER : contains
```

### B. Grain Operations, Receipts, Releases & Ledgers

```mermaid
erDiagram
    TRADER_MASTER ||--o{ INWARD_TRANSACTION : deposits
    WAREHOUSE_MASTER ||--o{ INWARD_TRANSACTION : receives
    GRAIN_MASTER ||--o{ INWARD_TRANSACTION : commodity
    INWARD_TRANSACTION ||--o{ INWARD_WEIGHMENT : weighed_by
    INWARD_TRANSACTION ||--o{ LOT_MASTER : generates_many
    INWARD_TRANSACTION ||--o{ QUALITY_TEST : inspected_by
    LOT_MASTER ||--o{ QUALITY_TEST : graded_by
    LOT_MASTER ||--o{ LOT_ALLOCATION : split_across_stacks
    STACK_MASTER ||--o{ LOT_ALLOCATION : stores

    TRADER_MASTER ||--o{ WAREHOUSE_RECEIPT : issued_to
    WAREHOUSE_RECEIPT ||--o{ RECEIPT_DETAIL : contains_many_lots
    LOT_MASTER ||--o{ RECEIPT_DETAIL : covered_in

    TRADER_MASTER ||--o{ OUTWARD_TRANSACTION : withdraws
    WAREHOUSE_RECEIPT ||--o{ OUTWARD_TRANSACTION : releases_against
    OUTWARD_TRANSACTION ||--o{ OUTWARD_DETAIL : releases_many_lots
    LOT_ALLOCATION ||--o{ OUTWARD_DETAIL : deducts_from

    INWARD_TRANSACTION ||--o| GATE_PASS : entry_pass
    OUTWARD_TRANSACTION ||--o| GATE_PASS : exit_pass

    LOT_MASTER ||--o{ STOCK_LEDGER : tracks_movements
    STACK_MASTER ||--o{ STOCK_LEDGER : stack_history

    LOT_MASTER ||--o{ STORAGE_CHARGES : billed_for
    TRADER_MASTER ||--o{ STORAGE_CHARGES : owes
    STORAGE_CHARGES ||--o{ PAYMENT_TRANSACTION : settled_by
    TRADER_MASTER ||--o{ PAYMENT_TRANSACTION : pays
    TRADER_MASTER ||--o{ TRADER_LEDGER : sub_ledger
```

---

## 3. Data Dictionary

### Master Tables (10)

| # | Table | Primary Key | Key Unique Constraints | Purpose |
|---|---|---|---|---|
| 1 | `Organization_Master` | `Organization_Id` | `Organization_Code`, `GSTIN` | SaaS tenant accounts & subscription plans |
| 2 | `Role_Master` | `Role_Id` | `(Organization_Id, Role_Code)` | Tenant-scoped RBAC roles |
| 3 | `Role_Permission` | `Role_Permission_Id` | `(Organization_Id, Role_Id, Module_Code)` | View/Create/Edit/Delete/Approve/Cancel/Export flags |
| 4 | `User_Master` | `User_Id` | `(Organization_Id, Username)`, `(Organization_Id, Email)` | Users with hashed passwords (`Password_Hash`), lockout & audit |
| 5 | `Unit_Master` | `Unit_Id` | `(Organization_Id, Unit_Code)` | Weight/bag units (`KG`, `QTL`, `MT`, `BAG50`, `BAG100`) |
| 6 | `Warehouse_Master` | `Warehouse_Id` | `(Organization_Id, Warehouse_Code)` | Physical warehouse facilities & WDRA licenses |
| 7 | `Godown_Master` | `Godown_Id` | `(Organization_Id, Warehouse_Id, Godown_Code)` | Godowns/chambers with capacity checks |
| 8 | `Stack_Master` | `Stack_Id` | `(Organization_Id, Godown_Id, Stack_Code)` | Stack locations with `Max_Bags` & `Max_Weight` checks |
| 9 | `Trader_Master` | `Trader_Id` | `(Organization_Id, Trader_Code)`, partial `GSTIN` | Depositors, farmers, FPOs, millers & KYC/credit |
| 10 | `Grain_Master` | `Grain_Id` | `(Organization_Id, Grain_Code)`, `(Organization_Id, Grain_Name)` | Commodities (`Wheat`, `Chana`, `Soybean`, `Paddy`, `Maize`, `Mustard`) & quality thresholds |

### Transaction Tables (14)

| # | Table | Primary Key | Key Cardinality / Constraints | Purpose |
|---|---|---|---|---|
| 11 | `Inward_Transaction` | `Inward_Id` | `(Organization_Id, Inward_No)`, `Idempotency_Key` | Incoming grain deposit header |
| 12 | `Inward_Weighment` | `Weighment_Id` | `(Organization_Id, Slip_No)`, active stage uniqueness | Weighbridge gross/tare/net weighments (`NUMERIC(18,3)`) |
| 13 | `Lot_Master` | `Lot_Id` | **`(Organization_Id, Lot_No)`**; 1 Inward → N Lots | Lot balances enforced by `CHECK` constraints |
| 14 | `Quality_Test` | `Quality_Test_Id` | `(Organization_Id, Test_No)` | Moisture, FM, damage, grade & pass/fail |
| 15 | `Lot_Allocation` | `Allocation_Id` | `(Org, Lot, Stack, Seq)`; 1 Lot → N Stacks | Physical stack split & remaining balance per stack |
| 16 | `Warehouse_Receipt` | `Receipt_Id` | `(Organization_Id, Receipt_No)`, `Idempotency_Key` | Receipt header, validity, pledge status & PDF path |
| 17 | `Receipt_Detail` | `Receipt_Detail_Id` | `(Org, Receipt_Id, Lot_Id)`; 1 Receipt → N Lots | Lots covered under each receipt |
| 18 | `Outward_Transaction` | `Outward_Id` | `(Organization_Id, Outward_No)`, `Idempotency_Key` | Partial/full release header |
| 19 | `Outward_Detail` | `Outward_Detail_Id` | `(Org, Outward, Lot, Alloc)`; 1 Outward → N Lots | Exact lot & stack quantities released |
| 20 | `Gate_Pass` | `Gate_Pass_Id` | `(Org, Gate_Pass_No)`, XOR inward/outward check | Physical entry/exit security gate pass |
| 21 | `Stock_Ledger` | `Stock_Ledger_Id` | **Append-only**, source-event unique | Complete physical stock movement ledger |
| 22 | `Storage_Charges` | `Charge_Id` | `(Org, Charge_No)`, active billing-period unique | Billing with exact GST & balance checks (`NUMERIC(18,2)`) |
| 23 | `Payment_Transaction` | `Payment_Id` | `(Org, Payment_No)`, active mode+ref unique | Payments, advances, refunds & adjustments |
| 24 | `Trader_Ledger` | `Trader_Ledger_Id` | **Append-only**, source-event unique | Financial sub-ledger with running balance |

---

## 4. Script Execution Order

| Order | File | Description |
|---|---|---|
| 0 | `Database/Scripts/000_create_database.sql` | Creates `grainstock_pro_dev` database |
| 1 | `Database/Scripts/001_extensions_and_functions.sql` | Installs `pgcrypto` & shared trigger functions |
| 2 | `Database/Scripts/002_master_tables.sql` | Creates all 10 master tables + composite FKs |
| 3 | `Database/Scripts/003_transaction_tables.sql` | Creates all 14 transaction tables + checks |
| 4 | `Database/Scripts/004_indexes_and_triggers.sql` | Creates anti-duplicate indexes, performance indexes & triggers |
| 5 | `Database/Scripts/005_seed_dev_data.sql` | Seeds 2 tenants, hashed dev users, 6 grains & end-to-end sample flow |

### Run Locally via `psql`
```powershell
psql -U postgres -f Database/Scripts/000_create_database.sql
psql -U postgres -d grainstock_pro_dev -v ON_ERROR_STOP=1 -f Database/run_all.sql
```

### Run via Docker Compose
```powershell
cd Database
docker compose up -d
```

---

## 5. Development Seed Credentials

All passwords are generated with **`pgcrypto` BCrypt (`gen_salt('bf', 10)`)** inside PostgreSQL — never stored as plain text:

| Organization | Email | Password (Dev Only) | Role |
|---|---|---|---|
| Malwa Agro Warehousing (`ID=1`) | `admin@malwaagro.dev` | `DevAdmin@123` | `SUPER_ADMIN` |
| Malwa Agro Warehousing (`ID=1`) | `operator@malwaagro.dev` | `DevOperator@123` | `OPERATOR` |
| Malwa Agro Warehousing (`ID=1`) | `accounts@malwaagro.dev` | `DevAccounts@123` | `ACCOUNTANT` |
| Deccan Grain Storage (`ID=2`) | `admin@deccangrain.dev` | `DevAdmin@123` | `SUPER_ADMIN` |

> **Convention Note:** For `Trader_Ledger` rows where `Source_Type = 'OPENING'`, populate `Source_Id = Trader_Id` so each trader in an organization maintains a unique opening balance entry.

---

## 6. Post-Execution Verification Queries

```sql
-- 1. Confirm all 24 base tables exist
SELECT COUNT(*) AS total_tables
FROM information_schema.tables
WHERE table_schema = 'public' AND table_type = 'BASE TABLE';

-- 2. Verify Lot & Stack physical balance reconciliation
SELECT l.Lot_No, l.Initial_Weight, l.Released_Weight, l.Available_Weight,
       SUM(a.Available_Weight) AS sum_stack_available
FROM Lot_Master l
JOIN Lot_Allocation a ON a.Organization_Id = l.Organization_Id AND a.Lot_Id = l.Lot_Id
GROUP BY l.Lot_No, l.Initial_Weight, l.Released_Weight, l.Available_Weight;

-- 3. Verify Godown occupied capacity matches stacks
SELECT g.Godown_Code, g.Occupied_Capacity, SUM(s.Current_Weight) AS sum_stack_weight
FROM Godown_Master g
JOIN Stack_Master s ON s.Organization_Id = g.Organization_Id AND s.Godown_Id = g.Godown_Id
GROUP BY g.Godown_Code, g.Occupied_Capacity;

-- 4. Verify Trader balance matches Trader_Ledger running balance
SELECT t.Trader_Code, t.Current_Balance,
       (SELECT tl.Running_Balance FROM Trader_Ledger tl
        WHERE tl.Organization_Id = t.Organization_Id AND tl.Trader_Id = t.Trader_Id
        ORDER BY tl.Entry_Date DESC, tl.Trader_Ledger_Id DESC LIMIT 1) AS ledger_balance
FROM Trader_Master t
WHERE t.Organization_Id = 1 AND t.Trader_Id = 1;
```
