# GrainStock Pro — Step-by-Step User Operations Guide

Yeh guide aapko **har user role ka kaam**, unka **daily workflow**, **permissions**, **screen-by-screen steps**, aur **database verification** bilkul simple bhasha mein samjhati hai.

---

## 1. App URLs & Dev Login Credentials

- **Frontend App:** http://localhost:4200/login
- **Swagger API Docs:** http://localhost:5050/swagger
- **DB Health Check:** http://localhost:5050/api/health/db
- **Database (pgAdmin 4):** Host `localhost` | Port `5432` | DB `grainstock_pro_dev` | User `postgres` | Password `postgres`

| Order | Organization Code | Email / Username | Password | Role | Naam |
|---|---|---|---|---|---|
| 1 | `MALWA-AGRO` | `admin@malwaagro.dev` (`malwa_admin`) | `DevAdmin@123` | `SUPER_ADMIN` | Rajesh Sharma |
| 2 | `MALWA-AGRO` | `operator@malwaagro.dev` (`malwa_operator`) | `DevOperator@123` | `OPERATOR` | Suresh Patel |
| 3 | `MALWA-AGRO` | `accounts@malwaagro.dev` (`malwa_accounts`) | `DevAccounts@123` | `ACCOUNTANT` | Priya Verma |
| 4 | `DECCAN-GRAIN` | `admin@deccangrain.dev` (`deccan_admin`) | `DevAdmin@123` | `SUPER_ADMIN` | Vikram Deshmukh |

> **Extra Ready Roles** (`role_master` mein already available hain — `SUPER_ADMIN` **User Master** se inke users bana sakta hai): **`WAREHOUSE_ADMIN`** aur **`TRADER`**.

---

## 2. Poora Warehouse Business Flow (Ek Nazar Mein)

```mermaid
flowchart LR
    A["1. Masters Setup<br/>(SUPER_ADMIN)"] --> B["2. Inward & Weighment<br/>(OPERATOR)"]
    B --> C["3. Quality Inspection<br/>(OPERATOR)"]
    C -->|PASS / CONDITIONAL| D["4. Lot Creation &<br/>Stack Allocation<br/>(OPERATOR)"]
    D --> E["5. Warehouse Receipt PDF<br/>(ADMIN / SUPER_ADMIN)"]
    D --> F["6. Storage Billing &<br/>Payments<br/>(ACCOUNTANT)"]
    D --> G["7. Outward Request<br/>(OPERATOR)"]
    G --> H["8. Outward Approve &<br/>Gate Pass<br/>(ADMIN / SUPER_ADMIN)"]
    H --> I["9. Stock Ledger &<br/>Reports<br/>(ADMIN / ALL ALLOWED)"]
```

---

## 3. Role-wise Permission Matrix (`MALWA-AGRO`)

| Module | `SUPER_ADMIN` | `WAREHOUSE_ADMIN` | `OPERATOR` | `ACCOUNTANT` | `TRADER` |
|---|---|---|---|---|---|
| **MASTERS** (Trader/Grain/WH/Godown/Stack/Unit) | Full | *(Add in Roles)* | Lookup dropdowns only | Lookup dropdowns only | No |
| **INWARD** (Gate & Weighment) | Full | View, Create, Edit, Approve, Cancel, Export | View, Create, Edit, Export | No | No |
| **QUALITY** (Inspection) | Full | *(Add in Roles)* | View, Create, Edit, Export | No | No |
| **LOTS** (Lot & Allocation & Transfer) | Full | *(Add in Roles)* | View, Create, Edit | No | No |
| **RECEIPTS** (WR PDF & Cancel Workflow) | Full | View, Create, Edit, Approve, Cancel, Export | No | No | View, Export |
| **OUTWARD** (Release & Gate Pass) | Full | View, Create, Edit, Approve, Cancel, Export | View, Create | No | No |
| **BILLING** (Rates, Charges, Payments) | Full | No | No | View, Create, Edit, Approve, Export | No |
| **USERS / ROLES** | Full | Manage non-system roles/users | No | No | No |

> **Important Note:** Abhi sidebar mein saare menu items sabko dikh sakte hain, lekin **Backend RBAC** har API call ko real-time check karta hai — agar user ko permission nahi hai toh **`403 Forbidden`** error banner aata hai.

---

## 4. Har User ka Step-by-Step Kaam

### User 1: `SUPER_ADMIN` — Rajesh Sharma (`admin@malwaagro.dev`)
**Kaam:** Poori company/warehouse ka malik/system administrator. Setup, permissions, final approvals, cancellations aur reports iske paas hote hain.

#### Step-by-Step Tasks
1. **Login & Dashboard** — `MALWA-AGRO` / `admin@malwaagro.dev` / `DevAdmin@123`.
   - Dashboard par 8 live KPIs (`Total Traders`, `Total Warehouses`, `Total Grain Stock in Quintals`, `Today's Inward`, `Today's Outward`, `Active Lots`, `Pending Receipts`, `Outstanding Charges`) aur 3 Chart.js graphs dekhein.
2. **Masters Setup (One-Time / As Needed)**
   - **Unit Master:** `KG`, `QTL` (Quintal = 100 kg — recommended standard), `MT`, `BAG50`, `BAG100`.
   - **Warehouse Master:** Main depot (capacity, address, WDRA license).
   - **Godown Master:** Warehouse ke andar godown rooms (combined capacity ≤ Warehouse capacity).
   - **Stack Master:** Godown ke andar chhatta/stacks (combined capacity ≤ Godown capacity).
   - **Grain Master:** Anaaj (`Wheat`, `Chana`, `Soybean`, `Paddy`, `Maize`, `Mustard`) + variety, HSN, bag weight (kg), moisture/foreign/damaged limits, default rate, GST %.
   - **Trader Master:** Kisan/Vyapari/FPO/Miller + contact, GSTIN/PAN, KYC status, address, bank, credit limit, opening balance. *(Non-zero opening balance automatic `trader_ledger` mein `OPENING` entry banata hai!)*
3. **User Master & Roles & Permissions**
   - Naye staff accounts banayein (e.g., `WAREHOUSE_ADMIN`, `OPERATOR`, `ACCOUNTANT`, `TRADER`).
   - **Roles & Permissions** screen par kisi custom role ke checkboxes update karein (`View`, `Create`, `Edit`, `Delete`, `Approve`, `Cancel`, `Export`).
4. **Approvals & Cancellations**
   - Operator ki **Outward Request** approve karein → stock atomic deduct hota hai.
   - Zaroorat padne par **Outward Cancel** karein → immutable `REVERSAL` (`IN`) entry se stock wapas aata hai.
   - **Warehouse Receipt Cancel Requests** ko Approve ya Reject karein.
   - Galat **Storage Charge** ya **Payment** ko cancel/reverse karein.
5. **Reports Center**
   - Saare **12 reports** filter karein (Date, Trader, Warehouse, Grain), aur **Excel (`.xlsx`)**, **PDF**, ya **Print** lein.

**Database Tables Affected:** Sabhi master tables + `user_master`, `role_master`, `role_permission`, aur approvals/cancellations.

---

### User 2: `OPERATOR` — Suresh Patel (`operator@malwaagro.dev`)
**Kaam:** Godown/gate ka daily operational staff — truck entry, kaanta toulai, quality test, lot banana, stack mein anaaj rakhna, aur release request dalna.

#### Step-by-Step Tasks
1. **Inward & Weighment** (`/inward`)
   - **`New Inward Entry`** click karein.
   - Trader, Warehouse, Grain Type, Unit (`QTL`), Vehicle No, Driver details bharein.
   - **Gross Weight** (bhari gaadi) aur **Tare Weight** (khali gaadi) aur **Bag Count** daalein.
   - System auto-calculate karega: **`Net Weight = Gross − Tare`**.
   - Agar alag-alag slips hain toh **`Add Weighment Slip`** (`GROSS` / `TARE` / `NET_FINAL` / `REWEIGH`) jodein.
   - Pehle **`Save Draft`** (status `DRAFT`) karein, ya complete hone par **`Submit Inward`** (status `WEIGHED`) dabayein → **`INW-YYYY-0001`** generate hota hai.
2. **Quality Inspection** (`/quality`)
   - Submitted inward select karein.
   - Sample ki **Moisture %**, **Foreign Matter %**, **Damaged Grain %**, **Grade**, **Inspector Name**, **Inspection Date**, aur **Test Result** (`PASS` / `CONDITIONAL_PASS` / `FAIL`) bharein.
   - Total defect/moisture sum `<= 100%` hona zaroori hai.
   - **Live infestation** hone par `PASS` mark nahi kar sakte.
   - `PASS`/`CONDITIONAL_PASS` hone par inward **`QUALITY_CHECKED`** ban jaata hai.
   - **`FAIL` hone par us inward se LOT nahi banega!**
3. **Lots & Allocation** (`/lots`)
   - Ready inward select karein → Unique **Lot Number** auto-generate hota hai (`GW-YYYY-000001`).
   - Ek inward se **multiple lots** bana sakte hain, par **total lot qty ≤ inward net weight**.
   - Lot apne aap inward ke **Trader, Warehouse, Grain, aur Unit** ko inherit karta hai (mix-up impossible!).
   - **`Allocate to Stacks`** se ek lot ko **ek ya multiple Godowns/Stacks** mein rakhein.
   - System stack & godown capacity check karta hai (alag units ko automatically normalize karke!).
   - Allocation hote hi **`stock_ledger`** mein immutable **`IN`** entry jud jaati hai.
4. **Outward Request** (`/outward`)
   - **`New Outward`** click karein → Trader & Warehouse select karein.
   - Available Lot & Stack select karein (available weight/bags saath dikhte hain).
   - Requested outward weight & bags (partial ya full) aur vehicle/driver details bharein.
   - Save karne par status **`PENDING_APPROVAL`** banta hai *(abhi stock deduct **nahi** hota — approval ka intezaar karta hai!)*.

**Operator Kya Nahi Kar Sakta (`403 Forbidden`):**
- Outward Approve ya Cancel nahi kar sakta.
- Billing, Charges, Payments nahi bana sakta.
- Trader Master PII list (`GET /api/traders`) ya Masters edit/delete nahi kar sakta *(dropdown `/lookup` use kar sakta hai)*.

**Database Tables Affected:** `inward_transaction`, `inward_weighment`, `quality_test`, `lot_master`, `lot_allocation`, `stack_master`, `godown_master`, `stock_ledger`, `outward_transaction` (pending).

---

### User 3: `WAREHOUSE_ADMIN` — Supervisor *(Create via User Master)*
**Kaam:** Godown supervisor jo ground operations par control aur approval rakhta hai, par system admin/billing settings nahi chhedta.

#### Step-by-Step Tasks
1. **Inward & Quality Review:** Operator ki entries check aur approve/cancel karna.
2. **Warehouse Receipts** (`/receipts`)
   - Lot allocate hone ke baad **`Generate Receipt`** click karein → **`WR-YYYY-000001`**.
   - Ek receipt mein **multiple lots** daal sakte hain (sabhi same Trader, Warehouse, aur Unit ke hone chahiye).
   - Receipt qty exact lot available qty se match honi chahiye.
   - Ek active lot **2 alag receipts** mein double-receipt nahi ho sakta!
   - **Print / Download / Reprint PDF** (A4 QuestPDF with warehouse logo, quality info, signatures).
   - Galat receipt ke liye **Request Cancellation → Approve/Reject Cancellation**.
3. **Outward Approval & Gate Pass** (`/outward`)
   - Operator ki `PENDING_APPROVAL` outward request ko check karke **`Approve`** karein *(Confirmation dialog ke saath)*.
   - Approve hote hi **atomically** update hota hai: `lot_allocation`, `lot_master` (full release par status `CLOSED`), `stack_master` (empty hone par `EMPTY`), `godown_master`, `receipt_detail`/`warehouse_receipt`, aur **`stock_ledger` (`OUT`)**.
   - Agar lot kisi **`PLEDGED` receipt** ke andar hai toh system release **block** kar dega!
   - Approve hone ke baad **`Generate Gate Pass`** (`GP-OUT-YYYY-000001`) aur **Outward Note / Gate Pass PDF** download karein.
4. **Stock & Ledger** (`/stock`) — Trader/Lot/Warehouse/Godown/Stack summaries aur immutable ledger check karein.

**Kya Nahi Kar Sakta:** `SUPER_ADMIN` user accounts ya system role permissions edit nahi kar sakta, aur Billing access nahi hai.

---

### User 4: `ACCOUNTANT` — Priya Verma (`accounts@malwaagro.dev`)
**Kaam:** Kiraya (storage charges), loading/unloading fees, GST, payments, aur trader ka financial hisaab-kitaab (`trader_ledger`).

#### Step-by-Step Tasks
1. **Rate Configs** (`/billing` → **Rate Configs** tab)
   - Configurable charging rules dekhein ya naye banayein:
     - `DAILY_PER_QUINTAL` / `DAILY_PER_BAG`
     - `MONTHLY_PER_QUINTAL` / `MONTHLY_PER_BAG` *(Prorated daily ya full month ceiling)*
     - `FIXED_PER_QUINTAL` / `FIXED_PER_BAG` *(Loading/Unloading)*
     - `FLAT_AMOUNT` *(Fumigation/Other)*
   - Min bill days, days-in-month basis (28–31), aur default CGST/SGST/IGST % set kar sakte hain.
   - *(Rule: IGST ko CGST/SGST ke saath mix nahi kar sakte; negative GST % blocked hai!)*
2. **Generate Storage Charges** (`/billing` → **Storage Charges** tab)
   - Lot, Rate Config, `Billing From`, `Billing To`, aur optional discount/GST select karein.
   - **`Preview`** se formula aur exact amount verify karein.
   - System **`stock_ledger` history** se partial/full mid-period outward ke hisaab se **time-weighted average stock** calculate karta hai!
   - **Generate Bill** click karne par **`CHG-YYYY-000001`** banta hai, **`trader_master.current_balance`** badhta hai, aur **`trader_ledger`** mein **`DEBIT`** entry padti hai.
   - Same lot + charge type ke liye **overlapping date period** DB aur backend dono level par **blocked** hai!
3. **Record Payments** (`/billing` → **Payments** tab)
   - **Bill-wise Partial/Full Payment:** `Pay` button se specific charge select karke amount daalein (`CASH` / `NEFT` / `RTGS` / `IMPS` / `UPI` / `CHEQUE` / `DD`).
   - **Advance / On-Account Payment:** Bina `ChargeId` ke save karein — `unallocated_amount` mein save rehta hai (baad mein API `POST /api/billing/payments/{id}/allocate` se bill par adjust kar sakte hain).
   - **Refund:** Unallocated `REFUND` record hota hai (`DEBIT` in `trader_ledger`) — kisi charge bill ko galat `PAID` mark nahi kar sakta!
   - **Payment Receipt PDF** download karein.
4. **Trader Ledger & Outstanding** (`/billing` → **Trader Ledger** tab)
   - Har trader ka `DEBIT`, `CREDIT`, `REVERSAL`, aur `Running Balance` verify karein.

**Kya Nahi Kar Sakti:** Inward, Quality, Lots, ya Outward create/approve nahi kar sakti (`403 Forbidden`); Charge Cancel sirf Admin/Super Admin kar sakta hai.

**Database Tables Affected:** `billing_rate_config`, `storage_charges`, `payment_transaction`, `trader_ledger`, `trader_master.current_balance`, `billing_audit_log`.

---

### User 5: `TRADER` — Depositor Read-Only Role *(Create via User Master)*
**Kaam:** Vyapari/kisan apne jama anaaj ki **Warehouse Receipts** dekh aur PDF download kar sake — koi entry badal nahi sakta.
- **Allowed:** `RECEIPTS` → `View` & `Export` PDF.
- **Blocked:** Baaki sabhi creation/editing/other-module endpoints (`403 Forbidden`).

---

### User 6: Second Tenant `SUPER_ADMIN` — Vikram Deshmukh (`admin@deccangrain.dev`)
**Kaam:** **Multi-Tenant Data Isolation** verify karna!
- **Login:** `DECCAN-GRAIN` / `admin@deccangrain.dev` / `DevAdmin@123`.
- **Expected:** Dashboard par **`Nagpur Kalamna Depot`**, **`0.000 QTL` stock**, **`0` active lots**, **`₹0.00` outstanding** dikhega.
- `MALWA-AGRO` ka **ek bhi** trader, lot, inward, receipt, outward, ya bill yahan **nahi** dikhega!

---

## 5. Complete End-to-End Practice Example (`200.000 QTL Wheat`)

Agar aap poora flow khud haath se chala kar dekhna chahte hain, toh is sequence mein karein:

1. **`SUPER_ADMIN` (`MALWA-AGRO`)**:
   - Trader add karein: `TRD-003` — `Patel Farm House` (Opening Balance `0`)
   - Grain add karein: `WHT-LOK` — `Wheat / Lokwan` (`QTL`, `50 kg` bag)
   - *Logout*
2. **`OPERATOR` (`MALWA-AGRO`)**:
   - **Inward:** `Patel Farm House`, `Indore Main Depot`, `Wheat / Lokwan`, `QTL`, Vehicle `MP09HG4521`, Gross `285.500`, Tare `85.500` → Net **`200.000 QTL`**, `400` bags → **Submit Inward**
   - **Quality:** Moisture `11.5%`, Foreign `1.0%`, Damaged `1.5%`, Grade `GRADE_A`, Result `PASS` → Save
   - **Lots:** Create Lot from that inward (`200.000 QTL`, `400` bags) → **Allocate** `100.000 QTL` to Stack A & `100.000 QTL` to Stack B
   - **Outward Request:** Request partial release of `50.000 QTL` (`100` bags) from Stack A (`PENDING_APPROVAL`)
   - *Logout*
3. **`SUPER_ADMIN` (`MALWA-AGRO`)**:
   - **Warehouse Receipt:** Generate Receipt for the new lot (`200.000 QTL`) → Download PDF *(note: receipt banne ke baad outward test karein!)*
   - **Outward:** Approve the `50.000 QTL` request → Stock becomes **`150.000 QTL`** (`Lot` = `PARTIAL_RELEASE`, Receipt = `PARTIAL_RELEASED`) → Generate **Gate Pass** PDF
   - *Logout*
4. **`ACCOUNTANT` (`MALWA-AGRO`)**:
   - **Billing:** Generate **Daily** ya **Monthly** storage charge for that lot (check Preview formula first!)
   - **Payment:** Record partial payment (e.g. `₹1,000.00` via `UPI`) → Download Payment Receipt PDF → Check **Trader Ledger** & **Outstanding Balance**!
5. **`DECCAN-GRAIN` (`admin@deccangrain.dev`)**:
   - Confirm **`0.000 QTL`** — upar wala koi bhi record yahan nahi dikhna chahiye!

---

## 6. Common System Errors & Unka Matlab

| Error | Kyun Aata Hai |
|---|---|
| `403 Forbidden` | Current user role ko us module/action ki permission nahi hai (RBAC active hai!). |
| `Cannot create a lot because the latest quality inspection FAILED` | Inward ka latest quality test `FAIL` hai — re-inspect karein ya reject karein. |
| `Lot is pledged under Warehouse Receipt ...` | Bank-pledged receipt ka anaaj release nahi ho sakta jab tak unpledge na ho. |
| `Billing period overlaps with existing active charge` | Same lot aur charge type ka bill us date range ke liye pehle se bana hua hai. |
| `A REFUND payment cannot be linked directly to a charge bill` | Refund ko unallocated trader account entry ke roop mein record karein. |
| `Cannot deactivate ... while it holds stock / non-zero balance` | Active stock, godown, ya balance wale master ko deactivate nahi kar sakte. |
| `Stack/Godown capacity exceeded` | Allocation weight/bags selected stack ya godown ki remaining limit se zyada hai. |
| `404 Not Found` (dusri org ke ID par) | Multi-tenant isolation — ek company dusri company ka record access nahi kar sakti. |

---

## 7. pgAdmin 4 Quick Verification Queries

`grainstock_pro_dev` → Right-Click → **Query Tool** mein ye queries run karke data verify karein:

```sql
-- 1. Lot stock vs Allocation stock match hona chahiye
SELECT
  (SELECT COALESCE(SUM(available_weight), 0) FROM lot_master WHERE lot_status <> 'CANCELLED') AS lot_available,
  (SELECT COALESCE(SUM(available_weight), 0) FROM lot_allocation WHERE allocation_status <> 'CANCELLED') AS alloc_available;

-- 2. Godown occupied vs Stack current match hona chahiye
SELECT
  (SELECT COALESCE(SUM(occupied_capacity), 0) FROM godown_master WHERE is_active = TRUE) AS godown_occupied,
  (SELECT COALESCE(SUM(current_weight), 0) FROM stack_master WHERE is_active = TRUE) AS stack_current;

-- 3. Trader balance vs latest Trader Ledger running balance
SELECT t.trader_code, t.business_name, t.current_balance,
       (SELECT tl.running_balance FROM trader_ledger tl
        WHERE tl.organization_id = t.organization_id AND tl.trader_id = t.trader_id
        ORDER BY tl.trader_ledger_id DESC LIMIT 1) AS ledger_balance
FROM trader_master t
ORDER BY t.organization_id, t.trader_id;

-- 4. Latest 15 stock movements (IN / OUT / REVERSAL / TRANSFER)
SELECT entry_no, movement_date, source_type, movement_type, weight_in, weight_out, balance_weight, remarks
FROM stock_ledger
ORDER BY stock_ledger_id DESC
LIMIT 15;
```
