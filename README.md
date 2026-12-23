# GrainStock Pro

SaaS-based **Grain Warehouse Management System** for private grain warehouses managing commodities such as Wheat, Chana, Soybean, Paddy, Maize, and Mustard.

## Architecture

Backend follows a clean three-layer architecture:

```
Controller → Manager → DBHelper (Dapper + Npgsql)
```

### Design Standards
- **Multi-tenant isolation:** Tenant-scoped tables carry `organization_id` with foreign keys and composite indexes.
- **Numeric precision:** Use `NUMERIC(18, 3)` / `decimal` for weights and `NUMERIC(18, 2)` / `decimal` for financial amounts.
- **Transactions:** All stock-affecting operations execute inside PostgreSQL transactions via `IDbHelper.ExecuteInTransactionAsync`.
- **Audit fields:** Transactional tables include `created_at`, `created_by`, `updated_at`, `updated_by`, and soft-delete flags.
- **Security:** Passwords must always be securely hashed (never stored in plain text). JWT secrets and production DB credentials must be stored in User Secrets / environment variables.

## Technology Stack

| Layer | Technology | Version / Status in Current Environment |
|---|---|---|
| Frontend | Angular + Angular Material | Angular CLI `22.1.8`, Node `24.21.0` |
| Backend | ASP.NET Core Web API | Target `net9.0` (SDK `9.0.315` installed; retarget to `net10.0` once .NET 10 SDK is installed) |
| Database | PostgreSQL | Not installed locally yet (configured via `DefaultConnection`) |
| Data Access | Dapper + Npgsql | `Dapper 2.1.86`, `Npgsql 10.0.3` |
| Auth | JWT Bearer | Configured skeleton (auth endpoints in Phase 2) |
| PDF | QuestPDF | `2026.8.0` (Community license set; review for commercial SaaS deployment) |
| API Docs | Swashbuckle Swagger | `6.7.0` with Bearer token support |

> **Environment Note:** This machine currently has **.NET SDK 9.0.315** (and runtimes 8.0 / 9.0) rather than **.NET 10 SDK**, and PostgreSQL is not installed/running on port `5432`. The backend targets `net9.0` so it builds and runs immediately, and can be switched to `net10.0` in `GrainStockPro.Api.csproj` once the .NET 10 SDK is installed.

## Solution Structure

```
Warehouse_Management/
├── GrainStockPro.sln
├── README.md
├── .gitignore
├── Backend/
│   └── GrainStockPro.Api/
│       ├── Controllers/        # REST API controllers (HealthController)
│       ├── Managers/           # Business logic layer (IHealthManager, HealthManager)
│       ├── DBHelper/           # Dapper + Npgsql data access & transactions
│       ├── Common/             # ApiResponse<T>, DatabaseSettings, JwtSettings
│       ├── DTOs/               # Request/response contracts
│       ├── Middleware/         # GlobalExceptionMiddleware
│       ├── Models/             # Domain models (upcoming phases)
│       ├── Reports/            # QuestPDF generators (upcoming phases)
│       ├── appsettings.json
│       ├── appsettings.Development.json
│       └── Program.cs
├── Database/
│   └── Scripts/
│       └── 000_create_database.sql
└── Frontend/
    ├── angular.json
    ├── package.json
    └── src/
        ├── environments/       # environment.ts / environment.development.ts
        └── app/
            ├── core/           # Models & HealthService
            └── features/
                └── dashboard/  # Starter executive dashboard shell
```

## Setup Instructions

### 1. Prerequisites
- .NET SDK 9.0+ (or .NET 10 SDK once installed)
- Node.js 22+ / 24+ and npm
- PostgreSQL 15+ (local or Docker)

### 2. PostgreSQL Setup
1. Install and start PostgreSQL on port `5432`.
2. Run the bootstrap script:
   ```bash
   psql -U postgres -f Database/Scripts/000_create_database.sql
   ```
3. Configure your connection string securely (recommended for development using User Secrets):
   ```bash
   cd Backend/GrainStockPro.Api
   dotnet user-secrets init
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=grainstock_pro_dev;Username=postgres;Password=YOUR_PASSWORD"
   dotnet user-secrets set "Jwt:SigningKey" "YOUR_SECURE_RANDOM_KEY_AT_LEAST_32_CHARACTERS"
   ```

### 3. Run the Backend API
```bash
dotnet restore GrainStockPro.sln
dotnet build GrainStockPro.sln
dotnet run --project Backend/GrainStockPro.Api --launch-profile http
```
- API base URL: `http://localhost:5050`
- Swagger UI: `http://localhost:5050/swagger`
- Health check: `GET http://localhost:5050/api/health`
- DB connectivity check: `GET http://localhost:5050/api/health/db`

### 4. Run the Angular Frontend
```bash
cd Frontend
npm install
npm start
```
- Frontend URL: `http://localhost:4200`

## Phased Roadmap
1. **Phase 1 (Current):** Solution structure, Git repo, ASP.NET Core Web API, PostgreSQL/Dapper `DBHelper`, Swagger, Angular + Material starter dashboard, README.
2. **Phase 2:** Multi-tenant organizations, user management, password hashing, JWT authentication & refresh tokens.
3. **Phase 3:** Traders, commodities, quality parameters, godowns, and stack locations.
4. **Phase 4:** Gate entry, gross/tare/net weighment, and quality inspection.
5. **Phase 5:** Lot creation, stack allocation, and QuestPDF warehouse receipts.
6. **Phase 6:** Partial/full grain releases, transactional stock ledger, invoicing, and audit logs.
