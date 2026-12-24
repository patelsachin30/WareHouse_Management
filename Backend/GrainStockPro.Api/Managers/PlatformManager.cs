using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

public sealed class PlatformManager : IPlatformManager
{
    private const string PlatformOrgCode = "GRAIN-PLATFORM";

    private static readonly (string Code, string Name)[] AllModules =
    [
        ("MASTERS",  "Masters Management"),
        ("INWARD",   "Inward & Weighment"),
        ("QUALITY",  "Quality Inspection"),
        ("LOTS",     "Lots & Allocation"),
        ("RECEIPTS", "Warehouse Receipts"),
        ("OUTWARD",  "Outward & Release"),
        ("STOCK",    "Stock & Ledger"),
        ("BILLING",  "Charges & Payments"),
        ("REPORTS",  "Reports Center"),
        ("USERS",    "User Management"),
        ("ROLES",    "Roles & Permissions")
    ];

    private readonly IDbHelper _dbHelper;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ICurrentTenantService _tenant;

    public PlatformManager(
        IDbHelper dbHelper,
        IPasswordHasher passwordHasher,
        ICurrentTenantService tenant)
    {
        _dbHelper = dbHelper;
        _passwordHasher = passwordHasher;
        _tenant = tenant;
    }

    public async Task<PlatformSummaryDto> GetSummaryAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                COUNT(*)::INT AS total_organizations,
                COUNT(*) FILTER (WHERE o.is_active = TRUE AND o.subscription_status = 'ACTIVE')::INT AS active_organizations,
                COUNT(*) FILTER (WHERE o.is_active = FALSE OR o.subscription_status <> 'ACTIVE')::INT AS suspended_organizations,
                (SELECT COUNT(*)::INT FROM warehouse_master w
                 JOIN organization_master ow ON ow.organization_id = w.organization_id
                 WHERE ow.organization_code <> @PlatformCode) AS total_warehouses,
                (SELECT COUNT(*)::INT FROM user_master u
                 JOIN organization_master ou ON ou.organization_id = u.organization_id
                 WHERE ou.organization_code <> @PlatformCode) AS total_users
            FROM organization_master o
            WHERE o.organization_code <> @PlatformCode;
            """;

        return await _dbHelper.QueryFirstOrDefaultAsync<PlatformSummaryDto>(
            sql, new { PlatformCode = PlatformOrgCode }, cancellationToken: ct)
            ?? new PlatformSummaryDto();
    }

    public async Task<PagedResult<PlatformOrganizationDto>> GetOrganizationsAsync(
        string? search, string? subscriptionStatus, string? subscriptionPlan,
        int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var pattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";
        var statusFilter = string.IsNullOrWhiteSpace(subscriptionStatus) ? null : subscriptionStatus.Trim().ToUpperInvariant();
        var planFilter = string.IsNullOrWhiteSpace(subscriptionPlan) ? null : subscriptionPlan.Trim().ToUpperInvariant();

        const string countSql = """
            SELECT COUNT(*)::INT
            FROM organization_master o
            WHERE o.organization_code <> @PlatformCode
              AND (@Status::TEXT IS NULL OR o.subscription_status = @Status)
              AND (@Plan::TEXT IS NULL OR o.subscription_plan = @Plan)
              AND (@Pattern::TEXT IS NULL OR
                   o.organization_code ILIKE @Pattern OR
                   o.organization_name ILIKE @Pattern OR
                   o.city ILIKE @Pattern OR
                   o.email ILIKE @Pattern);
            """;

        const string listSql = """
            SELECT
                o.organization_id,
                o.organization_code,
                o.organization_name,
                o.legal_name,
                o.gstin,
                o.pan,
                o.wdra_license_no,
                o.email,
                o.phone,
                o.address_line1,
                o.address_line2,
                o.city,
                o.state,
                o.pincode,
                o.subscription_plan,
                o.subscription_status,
                o.subscription_expires_on,
                o.max_warehouses,
                o.is_active,
                (SELECT COUNT(*)::INT FROM warehouse_master w WHERE w.organization_id = o.organization_id AND w.is_active = TRUE) AS warehouse_count,
                (SELECT COUNT(*)::INT FROM user_master u WHERE u.organization_id = o.organization_id) AS user_count,
                pa.email AS primary_admin_email,
                pa.username AS primary_admin_username,
                o.created_on,
                o.modified_on
            FROM organization_master o
            LEFT JOIN LATERAL (
                SELECT u.email, u.username
                FROM user_master u
                INNER JOIN role_master r ON r.organization_id = u.organization_id AND r.role_id = u.role_id
                WHERE u.organization_id = o.organization_id AND UPPER(r.role_code) = 'SUPER_ADMIN'
                ORDER BY u.user_id ASC
                LIMIT 1
            ) pa ON TRUE
            WHERE o.organization_code <> @PlatformCode
              AND (@Status::TEXT IS NULL OR o.subscription_status = @Status)
              AND (@Plan::TEXT IS NULL OR o.subscription_plan = @Plan)
              AND (@Pattern::TEXT IS NULL OR
                   o.organization_code ILIKE @Pattern OR
                   o.organization_name ILIKE @Pattern OR
                   o.city ILIKE @Pattern OR
                   o.email ILIKE @Pattern)
            ORDER BY o.created_on DESC, o.organization_id DESC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new
        {
            PlatformCode = PlatformOrgCode,
            Status = statusFilter,
            Plan = planFilter,
            Pattern = pattern,
            PageSize = pageSize,
            Offset = offset
        };

        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<PlatformOrganizationDto>(listSql, param, cancellationToken: ct);
        return PagedResult<PlatformOrganizationDto>.Create(items, total, page, pageSize);
    }

    public Task<string> GetNextOrganizationCodeAsync(CancellationToken ct = default)
        => MasterCodeGenerator.GenerateOrganizationCodeAsync(_dbHelper, null, ct);

    public async Task<PlatformOrganizationDto> GetOrganizationByIdAsync(long orgId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                o.organization_id,
                o.organization_code,
                o.organization_name,
                o.legal_name,
                o.gstin,
                o.pan,
                o.wdra_license_no,
                o.email,
                o.phone,
                o.address_line1,
                o.address_line2,
                o.city,
                o.state,
                o.pincode,
                o.subscription_plan,
                o.subscription_status,
                o.subscription_expires_on,
                o.max_warehouses,
                o.is_active,
                (SELECT COUNT(*)::INT FROM warehouse_master w WHERE w.organization_id = o.organization_id AND w.is_active = TRUE) AS warehouse_count,
                (SELECT COUNT(*)::INT FROM user_master u WHERE u.organization_id = o.organization_id) AS user_count,
                pa.email AS primary_admin_email,
                pa.username AS primary_admin_username,
                o.created_on,
                o.modified_on
            FROM organization_master o
            LEFT JOIN LATERAL (
                SELECT u.email, u.username
                FROM user_master u
                INNER JOIN role_master r ON r.organization_id = u.organization_id AND r.role_id = u.role_id
                WHERE u.organization_id = o.organization_id AND UPPER(r.role_code) = 'SUPER_ADMIN'
                ORDER BY u.user_id ASC
                LIMIT 1
            ) pa ON TRUE
            WHERE o.organization_id = @OrgId AND o.organization_code <> @PlatformCode;
            """;

        return await _dbHelper.QueryFirstOrDefaultAsync<PlatformOrganizationDto>(
            sql, new { OrgId = orgId, PlatformCode = PlatformOrgCode }, cancellationToken: ct)
            ?? throw new NotFoundException("Organization not found.");
    }

    public async Task<PlatformOrganizationDto> OnboardOrganizationAsync(
        OnboardOrganizationRequestDto request, CancellationToken ct = default)
    {
        var gstin = string.IsNullOrWhiteSpace(request.Gstin) ? null : request.Gstin.Trim().ToUpperInvariant();
        var pan = string.IsNullOrWhiteSpace(request.Pan) ? null : request.Pan.Trim().ToUpperInvariant();

        if (gstin is not null)
        {
            var gstExists = await _dbHelper.ExecuteScalarAsync<bool>(
                "SELECT EXISTS (SELECT 1 FROM organization_master WHERE UPPER(gstin) = @Gstin);",
                new { Gstin = gstin }, cancellationToken: ct);
            if (gstExists)
            {
                throw new ConflictException($"GSTIN '{gstin}' is already registered with another organization.");
            }
        }

        var planCode = request.SubscriptionPlan.Trim().ToUpperInvariant();
        var selectedPlan = await GetActivePlanOrThrowAsync(planCode, requireActive: true, ct);
        var todayIst = DateOnly.FromDateTime(DateTime.UtcNow.AddMinutes(330));
        var computedExpiresOn = todayIst.AddDays(selectedPlan.DurationDays);

        var passwordHash = _passwordHasher.HashPassword(request.AdminPassword);

        var newOrgId = await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var orgCode = await MasterCodeGenerator.GenerateOrganizationCodeAsync(_dbHelper, tx, ct);

            // 1. Create Organization
            const string orgSql = """
                INSERT INTO organization_master (
                    organization_code, organization_name, legal_name, gstin, pan, wdra_license_no,
                    email, phone, address_line1, address_line2, city, state, pincode,
                    subscription_plan, subscription_status, subscription_expires_on, max_warehouses, is_active, created_by
                )
                VALUES (
                    @OrgCode, @OrgName, @LegalName, @Gstin, @Pan, @WdraLicenseNo,
                    @Email, @Phone, @AddressLine1, @AddressLine2, @City, @State, @Pincode,
                    @Plan, 'ACTIVE', @ExpiresOn, @MaxWarehouses, TRUE, @CreatedBy
                )
                RETURNING organization_id;
                """;

            var orgId = await _dbHelper.ExecuteScalarAsync<long>(orgSql, new
            {
                OrgCode = orgCode,
                OrgName = request.OrganizationName.Trim(),
                LegalName = request.LegalName.Trim(),
                Gstin = gstin,
                Pan = pan,
                WdraLicenseNo = request.WdraLicenseNo?.Trim(),
                Email = request.Email.Trim().ToLowerInvariant(),
                Phone = request.Phone.Trim(),
                AddressLine1 = request.AddressLine1.Trim(),
                AddressLine2 = request.AddressLine2?.Trim(),
                City = request.City.Trim(),
                State = request.State.Trim(),
                Pincode = request.Pincode.Trim(),
                Plan = planCode,
                ExpiresOn = computedExpiresOn,
                MaxWarehouses = selectedPlan.DefaultMaxWarehouses,
                CreatedBy = _tenant.UserId
            }, tx, cancellationToken: ct);

            // 2. Create Standard System Roles for this Organization
            var roleDefs = new (string Code, string Name, string Desc)[]
            {
                ("SUPER_ADMIN",     "Super Admin",     "Full access across organization settings and operations"),
                ("WAREHOUSE_ADMIN", "Warehouse Admin", "Manages godowns, stacks, approvals, and receipts"),
                ("OPERATOR",        "Operator",        "Handles gate entry, weighment, quality, lots, outward"),
                ("ACCOUNTANT",      "Accountant",      "Manages storage charges, payments, and trader ledger"),
                ("TRADER",          "Trader",          "Read-only portal view for own deposits and receipts")
            };

            var roleIds = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            foreach (var (rCode, rName, rDesc) in roleDefs)
            {
                var rId = await _dbHelper.ExecuteScalarAsync<long>("""
                    INSERT INTO role_master (
                        organization_id, role_code, role_name, description, is_system_role, is_active, created_by
                    )
                    VALUES (@OrgId, @Code, @Name, @Desc, TRUE, TRUE, NULL)
                    RETURNING role_id;
                    """,
                    new { OrgId = orgId, Code = rCode, Name = rName, Desc = rDesc },
                    tx, cancellationToken: ct);
                roleIds[rCode] = rId;
            }

            // 3. Create Primary Organization SUPER_ADMIN User first so tenant-scoped audit FKs stay valid
            var adminUserId = await _dbHelper.ExecuteScalarAsync<long>("""
                INSERT INTO user_master (
                    organization_id, role_id, username, email, mobile_no, full_name,
                    password_hash, password_changed_on, is_email_verified, is_active, created_by
                )
                VALUES (
                    @OrgId, @RoleId, @Username, @Email, @MobileNo, @FullName,
                    @PasswordHash, NOW(), TRUE, TRUE, NULL
                )
                RETURNING user_id;
                """,
                new
                {
                    OrgId = orgId,
                    RoleId = roleIds["SUPER_ADMIN"],
                    Username = request.AdminUsername.Trim().ToLowerInvariant(),
                    Email = request.AdminEmail.Trim().ToLowerInvariant(),
                    MobileNo = request.AdminMobileNo.Trim(),
                    FullName = request.AdminFullName.Trim(),
                    PasswordHash = passwordHash
                },
                tx, cancellationToken: ct);

            // 4. Seed Default RBAC Permission Matrix (attributed to the new org's adminUserId)
            const string permSql = """
                INSERT INTO role_permission (
                    organization_id, role_id, module_code, module_name,
                    can_view, can_create, can_edit, can_delete, can_approve, can_cancel, can_export,
                    is_active, created_by
                )
                VALUES (
                    @OrgId, @RoleId, @ModuleCode, @ModuleName,
                    @View, @Create, @Edit, @Delete, @Approve, @Cancel, @Export,
                    TRUE, @CreatedBy
                );
                """;

            foreach (var (mCode, mName) in AllModules)
            {
                // SUPER_ADMIN gets full permissions on every module
                await _dbHelper.ExecuteAsync(permSql, new
                {
                    OrgId = orgId, RoleId = roleIds["SUPER_ADMIN"], ModuleCode = mCode, ModuleName = mName,
                    View = true, Create = true, Edit = true, Delete = true, Approve = true, Cancel = true, Export = true,
                    CreatedBy = adminUserId
                }, tx, cancellationToken: ct);
            }

            // WAREHOUSE_ADMIN defaults
            var whAdminPerms = new (string Mod, bool V, bool C, bool E, bool D, bool A, bool X, bool Ex)[]
            {
                ("INWARD",   true, true, true, false, true, true, true),
                ("QUALITY",  true, true, true, false, true, false, true),
                ("LOTS",     true, true, true, false, true, false, true),
                ("RECEIPTS", true, true, true, false, true, true, true),
                ("OUTWARD",  true, true, true, false, true, true, true),
                ("STOCK",    true, false, false, false, false, false, true),
                ("REPORTS",  true, false, false, false, false, false, true)
            };
            foreach (var p in whAdminPerms)
            {
                var modName = AllModules.First(m => m.Code == p.Mod).Name;
                await _dbHelper.ExecuteAsync(permSql, new
                {
                    OrgId = orgId, RoleId = roleIds["WAREHOUSE_ADMIN"], ModuleCode = p.Mod, ModuleName = modName,
                    View = p.V, Create = p.C, Edit = p.E, Delete = p.D, Approve = p.A, Cancel = p.X, Export = p.Ex,
                    CreatedBy = adminUserId
                }, tx, cancellationToken: ct);
            }

            // OPERATOR defaults
            var operatorPerms = new (string Mod, bool V, bool C, bool E, bool D, bool A, bool X, bool Ex)[]
            {
                ("INWARD",  true, true, true, false, false, false, true),
                ("QUALITY", true, true, true, false, false, false, true),
                ("LOTS",    true, true, true, false, false, false, false),
                ("OUTWARD", true, true, false, false, false, false, false),
                ("STOCK",   true, false, false, false, false, false, false)
            };
            foreach (var p in operatorPerms)
            {
                var modName = AllModules.First(m => m.Code == p.Mod).Name;
                await _dbHelper.ExecuteAsync(permSql, new
                {
                    OrgId = orgId, RoleId = roleIds["OPERATOR"], ModuleCode = p.Mod, ModuleName = modName,
                    View = p.V, Create = p.C, Edit = p.E, Delete = p.D, Approve = p.A, Cancel = p.X, Export = p.Ex,
                    CreatedBy = adminUserId
                }, tx, cancellationToken: ct);
            }

            // ACCOUNTANT defaults
            var accountantPerms = new (string Mod, bool V, bool C, bool E, bool D, bool A, bool X, bool Ex)[]
            {
                ("BILLING", true, true, true, false, true, false, true),
                ("REPORTS", true, false, false, false, false, false, true)
            };
            foreach (var p in accountantPerms)
            {
                var modName = AllModules.First(m => m.Code == p.Mod).Name;
                await _dbHelper.ExecuteAsync(permSql, new
                {
                    OrgId = orgId, RoleId = roleIds["ACCOUNTANT"], ModuleCode = p.Mod, ModuleName = modName,
                    View = p.V, Create = p.C, Edit = p.E, Delete = p.D, Approve = p.A, Cancel = p.X, Export = p.Ex,
                    CreatedBy = adminUserId
                }, tx, cancellationToken: ct);
            }

            // TRADER defaults (read-only own receipts)
            await _dbHelper.ExecuteAsync(permSql, new
            {
                OrgId = orgId, RoleId = roleIds["TRADER"], ModuleCode = "RECEIPTS", ModuleName = "Warehouse Receipts",
                View = true, Create = false, Edit = false, Delete = false, Approve = false, Cancel = false, Export = true,
                CreatedBy = adminUserId
            }, tx, cancellationToken: ct);

            // 5. Seed Standard Units of Measure (ready for immediate warehouse/grain setup)
            var units = new (string Code, string Name, decimal FactorKg, short Decimals, bool IsBase)[]
            {
                ("KG",     "Kilogram",          1.000m,    3, true),
                ("QTL",    "Quintal (100 Kg)",  100.000m,  3, false),
                ("MT",     "Metric Ton (1000)", 1000.000m, 3, false),
                ("BAG50",  "50 Kg Bag",         50.000m,   0, false),
                ("BAG100", "100 Kg Bag",        100.000m,  0, false)
            };
            foreach (var u in units)
            {
                await _dbHelper.ExecuteAsync("""
                    INSERT INTO unit_master (
                        organization_id, unit_code, unit_name, unit_category,
                        base_factor_kg, decimal_places, is_base_unit, is_active, created_by
                    )
                    VALUES (
                        @OrgId, @Code, @Name, 'WEIGHT',
                        @FactorKg, @Decimals, @IsBase, TRUE, @CreatedBy
                    );
                    """,
                    new { OrgId = orgId, u.Code, u.Name, u.FactorKg, u.Decimals, u.IsBase, CreatedBy = adminUserId },
                    tx, cancellationToken: ct);
            }

            return orgId;
        }, cancellationToken: ct);

        var createdOrg = await GetOrganizationByIdAsync(newOrgId, ct);
        await WriteAuditAsync("ORG_ONBOARDED", "ORGANIZATION", createdOrg.OrganizationId, createdOrg.OrganizationCode,
            $"Onboarded '{createdOrg.OrganizationName}' on plan {createdOrg.SubscriptionPlan} (MaxWH: {createdOrg.MaxWarehouses}, Expires: {createdOrg.SubscriptionExpiresOn:yyyy-MM-dd}).", ct);
        return createdOrg;
    }

    public async Task<PlatformOrganizationDto> UpdateOrganizationAsync(
        long orgId, UpdateOrganizationPlanRequestDto request, CancellationToken ct = default)
    {
        // Ensures target exists and is NOT the reserved GRAIN-PLATFORM org
        var existing = await GetOrganizationByIdAsync(orgId, ct);
        var planCode = request.SubscriptionPlan.Trim().ToUpperInvariant();
        var planChanged = !string.Equals(existing.SubscriptionPlan, planCode, StringComparison.OrdinalIgnoreCase);
        var selectedPlan = await GetActivePlanOrThrowAsync(planCode, requireActive: planChanged, ct);
        var todayIst = DateOnly.FromDateTime(DateTime.UtcNow.AddMinutes(330));
        var expiresOn = planChanged ? todayIst.AddDays(selectedPlan.DurationDays) : existing.SubscriptionExpiresOn;

        const string sql = """
            UPDATE organization_master
            SET organization_name = @OrgName,
                legal_name = @LegalName,
                email = @Email,
                phone = @Phone,
                subscription_plan = @Plan,
                subscription_status = @Status,
                subscription_expires_on = @ExpiresOn,
                max_warehouses = @MaxWarehouses,
                is_active = @IsActive,
                modified_by = @ModifiedBy
            WHERE organization_id = @OrgId AND organization_code <> @PlatformCode;
            """;

        await _dbHelper.ExecuteAsync(sql, new
        {
            OrgName = request.OrganizationName.Trim(),
            LegalName = request.LegalName.Trim(),
            Email = request.Email.Trim().ToLowerInvariant(),
            Phone = request.Phone.Trim(),
            Plan = planCode,
            Status = request.SubscriptionStatus.Trim().ToUpperInvariant(),
            ExpiresOn = expiresOn,
            MaxWarehouses = selectedPlan.DefaultMaxWarehouses,
            request.IsActive,
            ModifiedBy = _tenant.UserId,
            OrgId = orgId,
            PlatformCode = PlatformOrgCode
        }, cancellationToken: ct);

        var updated = await GetOrganizationByIdAsync(orgId, ct);
        await WriteAuditAsync("ORG_UPDATED", "ORGANIZATION", updated.OrganizationId, updated.OrganizationCode,
            $"Updated org (Plan: {existing.SubscriptionPlan} -> {updated.SubscriptionPlan}, Status: {existing.SubscriptionStatus} -> {updated.SubscriptionStatus}, Active: {updated.IsActive}, MaxWH: {updated.MaxWarehouses}).", ct);
        return updated;
    }

    public async Task<PlatformOrganizationDto> RenewOrganizationAsync(long orgId, CancellationToken ct = default)
    {
        var existing = await GetOrganizationByIdAsync(orgId, ct);
        var planCode = existing.SubscriptionPlan.Trim().ToUpperInvariant();
        var plan = await GetActivePlanOrThrowAsync(planCode, requireActive: true, ct);

        var todayIst = DateOnly.FromDateTime(DateTime.UtcNow.AddMinutes(330));
        var baseDate = existing.SubscriptionExpiresOn.HasValue && existing.SubscriptionExpiresOn.Value > todayIst
            ? existing.SubscriptionExpiresOn.Value
            : todayIst;
        var newExpiry = baseDate.AddDays(plan.DurationDays);

        await _dbHelper.ExecuteAsync("""
            UPDATE organization_master
            SET subscription_expires_on = @NewExpiry,
                subscription_status = 'ACTIVE',
                is_active = TRUE,
                max_warehouses = @MaxWh,
                modified_by = @ModifiedBy
            WHERE organization_id = @OrgId AND organization_code <> @PlatformCode;
            """,
            new
            {
                NewExpiry = newExpiry,
                MaxWh = plan.DefaultMaxWarehouses,
                ModifiedBy = _tenant.UserId,
                OrgId = orgId,
                PlatformCode = PlatformOrgCode
            },
            cancellationToken: ct);

        var renewed = await GetOrganizationByIdAsync(orgId, ct);
        await WriteAuditAsync("ORG_RENEWED", "ORGANIZATION", renewed.OrganizationId, renewed.OrganizationCode,
            $"Renewed plan {planCode} (+{plan.DurationDays} days). New expiry: {newExpiry:yyyy-MM-dd}.", ct);
        return renewed;
    }

    public async Task ResetPrimaryAdminPasswordAsync(long orgId, string newPassword, CancellationToken ct = default)
    {
        var org = await GetOrganizationByIdAsync(orgId, ct);

        var adminUserId = await _dbHelper.ExecuteScalarAsync<long?>("""
            SELECT u.user_id
            FROM user_master u
            INNER JOIN role_master r ON r.organization_id = u.organization_id AND r.role_id = u.role_id
            WHERE u.organization_id = @OrgId AND UPPER(r.role_code) = 'SUPER_ADMIN'
            ORDER BY u.user_id ASC
            LIMIT 1;
            """, new { OrgId = orgId }, cancellationToken: ct)
            ?? throw new NotFoundException("No SUPER_ADMIN user found for this organization.");

        var hash = _passwordHasher.HashPassword(newPassword);
        await _dbHelper.ExecuteAsync("""
            UPDATE user_master
            SET password_hash = @Hash,
                password_changed_on = NOW(),
                failed_login_attempts = 0,
                is_locked = FALSE,
                locked_until = NULL,
                modified_by = @ModifiedBy
            WHERE organization_id = @OrgId AND user_id = @UserId;
            """,
            new { Hash = hash, ModifiedBy = adminUserId, OrgId = orgId, UserId = adminUserId },
            cancellationToken: ct);

        await WriteAuditAsync("ADMIN_PASSWORD_RESET", "ORGANIZATION", org.OrganizationId, org.OrganizationCode,
            $"Reset primary SUPER_ADMIN password and unlocked account for '{org.PrimaryAdminUsername ?? org.PrimaryAdminEmail}'.", ct);
    }

    public Task<IReadOnlyList<SubscriptionPlanDto>> GetPlansAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                p.plan_id,
                p.plan_code,
                p.plan_name,
                p.description,
                p.default_max_warehouses,
                p.monthly_price,
                p.annual_price,
                p.duration_days,
                p.is_active,
                (SELECT COUNT(*)::INT FROM organization_master o
                 WHERE o.subscription_plan = p.plan_code AND o.organization_code <> @PlatformCode) AS organization_count,
                p.created_on,
                p.modified_on
            FROM subscription_plan_master p
            ORDER BY p.is_active DESC, p.monthly_price ASC, p.plan_code ASC;
            """;

        return _dbHelper.QueryAsync<SubscriptionPlanDto>(sql, new { PlatformCode = PlatformOrgCode }, cancellationToken: ct);
    }

    public async Task<SubscriptionPlanDto> CreatePlanAsync(SaveSubscriptionPlanRequestDto request, CancellationToken ct = default)
    {
        var code = request.PlanCode.Trim().ToUpperInvariant();
        var exists = await _dbHelper.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM subscription_plan_master WHERE UPPER(plan_code) = @Code);",
            new { Code = code }, cancellationToken: ct);
        if (exists)
        {
            throw new ConflictException($"Subscription plan code '{code}' already exists.");
        }

        const string sql = """
            INSERT INTO subscription_plan_master (
                plan_code, plan_name, description, default_max_warehouses,
                monthly_price, annual_price, duration_days, is_active, created_by
            )
            VALUES (
                @Code, @Name, @Desc, @MaxWh,
                @MonthlyPrice, @AnnualPrice, @DurationDays, @IsActive, @CreatedBy
            )
            RETURNING plan_id;
            """;

        var planId = await _dbHelper.ExecuteScalarAsync<long>(sql, new
        {
            Code = code,
            Name = request.PlanName.Trim(),
            Desc = request.Description?.Trim(),
            MaxWh = request.DefaultMaxWarehouses,
            request.MonthlyPrice,
            request.AnnualPrice,
            request.DurationDays,
            request.IsActive,
            CreatedBy = _tenant.UserId
        }, cancellationToken: ct);

        var createdPlan = await GetPlanByIdAsync(planId, ct);
        await WriteAuditAsync("PLAN_CREATED", "PLAN", createdPlan.PlanId, createdPlan.PlanCode,
            $"Created plan '{createdPlan.PlanName}' (MaxWH: {createdPlan.DefaultMaxWarehouses}, Days: {createdPlan.DurationDays}, Monthly: ₹{createdPlan.MonthlyPrice:0.00}).", ct);
        return createdPlan;
    }

    public async Task<SubscriptionPlanDto> UpdatePlanAsync(long planId, SaveSubscriptionPlanRequestDto request, CancellationToken ct = default)
    {
        await GetPlanByIdAsync(planId, ct);
        var code = request.PlanCode.Trim().ToUpperInvariant();

        var duplicate = await _dbHelper.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM subscription_plan_master WHERE UPPER(plan_code) = @Code AND plan_id <> @PlanId);",
            new { Code = code, PlanId = planId }, cancellationToken: ct);
        if (duplicate)
        {
            throw new ConflictException($"Subscription plan code '{code}' is already used by another plan.");
        }

        await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            const string sql = """
                UPDATE subscription_plan_master
                SET plan_code = @Code,
                    plan_name = @Name,
                    description = @Desc,
                    default_max_warehouses = @MaxWh,
                    monthly_price = @MonthlyPrice,
                    annual_price = @AnnualPrice,
                    duration_days = @DurationDays,
                    is_active = @IsActive,
                    modified_by = @ModifiedBy
                WHERE plan_id = @PlanId;
                """;

            await _dbHelper.ExecuteAsync(sql, new
            {
                Code = code,
                Name = request.PlanName.Trim(),
                Desc = request.Description?.Trim(),
                MaxWh = request.DefaultMaxWarehouses,
                request.MonthlyPrice,
                request.AnnualPrice,
                request.DurationDays,
                request.IsActive,
                ModifiedBy = _tenant.UserId,
                PlanId = planId
            }, tx, cancellationToken: ct);

            // Keep existing organizations on this plan aligned with the plan's warehouse limit
            await _dbHelper.ExecuteAsync("""
                UPDATE organization_master
                SET max_warehouses = @MaxWh,
                    modified_by = @ModifiedBy
                WHERE UPPER(subscription_plan) = @Code
                  AND organization_code <> @PlatformCode;
                """,
                new { MaxWh = request.DefaultMaxWarehouses, ModifiedBy = _tenant.UserId, Code = code, PlatformCode = PlatformOrgCode },
                tx, cancellationToken: ct);

            return true;
        }, cancellationToken: ct);

        var updatedPlan = await GetPlanByIdAsync(planId, ct);
        await WriteAuditAsync("PLAN_UPDATED", "PLAN", updatedPlan.PlanId, updatedPlan.PlanCode,
            $"Updated plan '{updatedPlan.PlanName}' (MaxWH: {updatedPlan.DefaultMaxWarehouses}, Days: {updatedPlan.DurationDays}, Monthly: ₹{updatedPlan.MonthlyPrice:0.00}, Active: {updatedPlan.IsActive}).", ct);
        return updatedPlan;
    }

    public async Task<PagedResult<PlatformAuditLogDto>> GetAuditLogsAsync(
        string? actionType, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var actionFilter = string.IsNullOrWhiteSpace(actionType) ? null : actionType.Trim().ToUpperInvariant();
        var pattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";

        const string countSql = """
            SELECT COUNT(*)::INT
            FROM platform_audit_log
            WHERE (@Action::TEXT IS NULL OR action_type = @Action)
              AND (@Pattern::TEXT IS NULL OR
                   COALESCE(target_code, '') ILIKE @Pattern OR
                   details ILIKE @Pattern OR
                   COALESCE(performed_by_email, '') ILIKE @Pattern);
            """;

        const string listSql = """
            SELECT audit_id, action_type, target_type, target_id, target_code,
                   details, performed_by_user_id, performed_by_email, performed_on
            FROM platform_audit_log
            WHERE (@Action::TEXT IS NULL OR action_type = @Action)
              AND (@Pattern::TEXT IS NULL OR
                   COALESCE(target_code, '') ILIKE @Pattern OR
                   details ILIKE @Pattern OR
                   COALESCE(performed_by_email, '') ILIKE @Pattern)
            ORDER BY performed_on DESC, audit_id DESC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new { Action = actionFilter, Pattern = pattern, PageSize = pageSize, Offset = offset };
        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<PlatformAuditLogDto>(listSql, param, cancellationToken: ct);
        return PagedResult<PlatformAuditLogDto>.Create(items, total, page, pageSize);
    }

    public Task<IReadOnlyList<PlatformWarehouseStockDto>> GetWarehouseStockAsync(
        long? organizationId, string? search, CancellationToken ct = default)
    {
        var pattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";

        const string sql = """
            WITH wh_metrics AS (
                SELECT
                    o.organization_id,
                    o.organization_code,
                    o.organization_name,
                    w.warehouse_id,
                    w.warehouse_code,
                    w.warehouse_name,
                    w.city,
                    w.state,
                    w.is_active,
                    (SELECT COUNT(*)::INT FROM godown_master g
                     WHERE g.organization_id = w.organization_id AND g.warehouse_id = w.warehouse_id AND g.is_active = TRUE) AS godown_count,
                    (SELECT COUNT(*)::INT FROM stack_master s
                     WHERE s.organization_id = w.organization_id AND s.warehouse_id = w.warehouse_id AND s.is_active = TRUE) AS stack_count,
                    (SELECT COUNT(*)::INT FROM lot_master l
                     WHERE l.organization_id = w.organization_id AND l.warehouse_id = w.warehouse_id AND l.is_cancelled = FALSE AND l.available_weight > 0) AS active_lot_count,
                    ROUND((w.total_capacity * wu.base_factor_kg) / 100.0, 3) AS total_capacity_qtl,
                    COALESCE((
                        SELECT ROUND(SUM((l.available_weight * lu.base_factor_kg) / 100.0), 3)
                        FROM lot_master l
                        INNER JOIN unit_master lu ON lu.organization_id = l.organization_id AND lu.unit_id = l.unit_id
                        WHERE l.organization_id = w.organization_id
                          AND l.warehouse_id = w.warehouse_id
                          AND l.is_cancelled = FALSE
                          AND l.available_weight > 0
                    ), 0.000) AS occupied_stock_qtl
                FROM warehouse_master w
                INNER JOIN organization_master o ON o.organization_id = w.organization_id
                INNER JOIN unit_master wu ON wu.organization_id = w.organization_id AND wu.unit_id = w.capacity_unit_id
                WHERE o.organization_code <> @PlatformCode
                  AND (@OrgId::BIGINT IS NULL OR o.organization_id = @OrgId)
                  AND (@Pattern::TEXT IS NULL OR
                       o.organization_code ILIKE @Pattern OR
                       o.organization_name ILIKE @Pattern OR
                       w.warehouse_code ILIKE @Pattern OR
                       w.warehouse_name ILIKE @Pattern OR
                       w.city ILIKE @Pattern)
            )
            SELECT
                organization_id,
                organization_code,
                organization_name,
                warehouse_id,
                warehouse_code,
                warehouse_name,
                city,
                state,
                is_active,
                godown_count,
                stack_count,
                active_lot_count,
                total_capacity_qtl,
                occupied_stock_qtl,
                GREATEST(total_capacity_qtl - occupied_stock_qtl, 0.000) AS available_capacity_qtl,
                CASE
                    WHEN total_capacity_qtl > 0
                    THEN ROUND((occupied_stock_qtl / total_capacity_qtl) * 100.0, 2)
                    ELSE 0.00
                END AS utilization_pct
            FROM wh_metrics
            ORDER BY organization_name ASC, warehouse_name ASC;
            """;

        return _dbHelper.QueryAsync<PlatformWarehouseStockDto>(
            sql,
            new { PlatformCode = PlatformOrgCode, OrgId = organizationId, Pattern = pattern },
            cancellationToken: ct);
    }

    private Task WriteAuditAsync(
        string actionType, string targetType, long? targetId, string? targetCode, string details, CancellationToken ct)
        => _dbHelper.ExecuteAsync("""
            INSERT INTO platform_audit_log (
                action_type, target_type, target_id, target_code, details, performed_by_user_id, performed_by_email
            )
            VALUES (@ActionType, @TargetType, @TargetId, @TargetCode, @Details, @UserId, @Email);
            """,
            new
            {
                ActionType = actionType,
                TargetType = targetType,
                TargetId = targetId,
                TargetCode = targetCode,
                Details = details,
                UserId = _tenant.UserId,
                Email = _tenant.Email
            },
            cancellationToken: ct);

    private async Task<SubscriptionPlanDto> GetPlanByIdAsync(long planId, CancellationToken ct)
    {
        const string sql = """
            SELECT
                p.plan_id,
                p.plan_code,
                p.plan_name,
                p.description,
                p.default_max_warehouses,
                p.monthly_price,
                p.annual_price,
                p.duration_days,
                p.is_active,
                (SELECT COUNT(*)::INT FROM organization_master o
                 WHERE o.subscription_plan = p.plan_code AND o.organization_code <> @PlatformCode) AS organization_count,
                p.created_on,
                p.modified_on
            FROM subscription_plan_master p
            WHERE p.plan_id = @PlanId;
            """;

        return await _dbHelper.QueryFirstOrDefaultAsync<SubscriptionPlanDto>(
            sql, new { PlanId = planId, PlatformCode = PlatformOrgCode }, cancellationToken: ct)
            ?? throw new NotFoundException("Subscription plan not found.");
    }

    private async Task<(bool IsActive, int DurationDays, int DefaultMaxWarehouses)> GetActivePlanOrThrowAsync(string planCode, bool requireActive, CancellationToken ct)
    {
        var plan = await _dbHelper.QueryFirstOrDefaultAsync<(bool IsActive, int DurationDays, int DefaultMaxWarehouses)?>(
            "SELECT is_active, duration_days, default_max_warehouses FROM subscription_plan_master WHERE UPPER(plan_code) = @Code LIMIT 1;",
            new { Code = planCode }, cancellationToken: ct);
        if (plan is null)
        {
            throw new AppException($"Subscription plan '{planCode}' does not exist.");
        }
        if (requireActive && !plan.Value.IsActive)
        {
            throw new AppException($"Subscription plan '{planCode}' is inactive and cannot be assigned.");
        }
        return plan.Value;
    }
}
