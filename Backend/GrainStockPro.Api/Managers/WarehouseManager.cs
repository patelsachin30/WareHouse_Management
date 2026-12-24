using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

public sealed class WarehouseManager : IWarehouseManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;

    public WarehouseManager(IDbHelper dbHelper, ICurrentTenantService tenant)
    {
        _dbHelper = dbHelper;
        _tenant = tenant;
    }

    public async Task<PagedResult<WarehouseDto>> GetPagedAsync(
        string? search, bool? isActive, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var pattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";
        var orgId = _tenant.OrganizationId;

        const string countSql = """
            SELECT COUNT(*)::INT
            FROM warehouse_master w
            WHERE w.organization_id = @OrgId
              AND (@IsActive::BOOLEAN IS NULL OR w.is_active = @IsActive)
              AND (@Pattern::TEXT IS NULL OR w.warehouse_code ILIKE @Pattern OR w.warehouse_name ILIKE @Pattern OR w.city ILIKE @Pattern);
            """;

        const string listSql = """
            SELECT w.warehouse_id, w.organization_id, w.warehouse_code, w.warehouse_name,
                   w.wdra_reg_no, w.license_valid_till, w.manager_user_id,
                   mu.full_name AS manager_name, w.contact_phone,
                   w.address_line1, w.address_line2, w.city, w.district, w.state, w.pincode,
                   w.total_capacity, w.capacity_unit_id, u.unit_code AS capacity_unit_code,
                   (SELECT COUNT(*)::INT FROM godown_master g
                    WHERE g.organization_id = w.organization_id AND g.warehouse_id = w.warehouse_id AND g.is_active = TRUE) AS godown_count,
                   w.is_active, w.created_on, w.modified_on
            FROM warehouse_master w
            INNER JOIN unit_master u ON u.organization_id = w.organization_id AND u.unit_id = w.capacity_unit_id
            LEFT JOIN user_master mu ON mu.organization_id = w.organization_id AND mu.user_id = w.manager_user_id
            WHERE w.organization_id = @OrgId
              AND (@IsActive::BOOLEAN IS NULL OR w.is_active = @IsActive)
              AND (@Pattern::TEXT IS NULL OR w.warehouse_code ILIKE @Pattern OR w.warehouse_name ILIKE @Pattern OR w.city ILIKE @Pattern)
            ORDER BY w.warehouse_name ASC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new { OrgId = orgId, IsActive = isActive, Pattern = pattern, PageSize = pageSize, Offset = offset };
        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<WarehouseDto>(listSql, param, cancellationToken: ct);
        return PagedResult<WarehouseDto>.Create(items, total, page, pageSize);
    }

    public Task<IReadOnlyList<LookupItemDto>> GetLookupAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT warehouse_id AS id, warehouse_code AS code, warehouse_name AS name
            FROM warehouse_master
            WHERE organization_id = @OrgId AND is_active = TRUE
            ORDER BY warehouse_name;
            """;
        return _dbHelper.QueryAsync<LookupItemDto>(sql, new { OrgId = _tenant.OrganizationId }, cancellationToken: ct);
    }

    public async Task<WarehouseDto> GetByIdAsync(long id, CancellationToken ct = default)
    {
        const string sql = """
            SELECT w.warehouse_id, w.organization_id, w.warehouse_code, w.warehouse_name,
                   w.wdra_reg_no, w.license_valid_till, w.manager_user_id,
                   mu.full_name AS manager_name, w.contact_phone,
                   w.address_line1, w.address_line2, w.city, w.district, w.state, w.pincode,
                   w.total_capacity, w.capacity_unit_id, u.unit_code AS capacity_unit_code,
                   (SELECT COUNT(*)::INT FROM godown_master g
                    WHERE g.organization_id = w.organization_id AND g.warehouse_id = w.warehouse_id AND g.is_active = TRUE) AS godown_count,
                   w.is_active, w.created_on, w.modified_on
            FROM warehouse_master w
            INNER JOIN unit_master u ON u.organization_id = w.organization_id AND u.unit_id = w.capacity_unit_id
            LEFT JOIN user_master mu ON mu.organization_id = w.organization_id AND mu.user_id = w.manager_user_id
            WHERE w.organization_id = @OrgId AND w.warehouse_id = @Id;
            """;
        return await _dbHelper.QueryFirstOrDefaultAsync<WarehouseDto>(
            sql, new { OrgId = _tenant.OrganizationId, Id = id }, cancellationToken: ct)
            ?? throw new NotFoundException("Warehouse not found in your organization.");
    }

    public async Task<WarehouseDto> CreateAsync(SaveWarehouseRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var code = request.WarehouseCode.Trim().ToUpperInvariant();
        await EnsureNoDuplicateCodeAsync(orgId, code, null, ct);
        await EnsureDependenciesExistAsync(orgId, request.CapacityUnitId, request.ManagerUserId, ct);

        const string sql = """
            INSERT INTO warehouse_master (
                organization_id, warehouse_code, warehouse_name, wdra_reg_no, license_valid_till,
                manager_user_id, contact_phone, address_line1, address_line2, city, district,
                state, pincode, total_capacity, capacity_unit_id, is_active, created_by
            )
            VALUES (
                @OrgId, @WarehouseCode, @WarehouseName, @WdraRegNo, @LicenseValidTill,
                @ManagerUserId, @ContactPhone, @AddressLine1, @AddressLine2, @City, @District,
                @State, @Pincode, @TotalCapacity, @CapacityUnitId, TRUE, @UserId
            )
            RETURNING warehouse_id;
            """;

        var newId = await _dbHelper.ExecuteScalarAsync<long>(sql, new
        {
            OrgId = orgId,
            WarehouseCode = code,
            WarehouseName = request.WarehouseName.Trim(),
            WdraRegNo = request.WdraRegNo?.Trim(),
            request.LicenseValidTill,
            request.ManagerUserId,
            ContactPhone = request.ContactPhone?.Trim(),
            AddressLine1 = request.AddressLine1.Trim(),
            AddressLine2 = request.AddressLine2?.Trim(),
            City = request.City.Trim(),
            District = request.District?.Trim(),
            State = request.State.Trim(),
            Pincode = request.Pincode.Trim(),
            request.TotalCapacity,
            request.CapacityUnitId,
            UserId = _tenant.UserId
        }, cancellationToken: ct);

        return await GetByIdAsync(newId, ct);
    }

    public async Task<WarehouseDto> UpdateAsync(long id, SaveWarehouseRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var code = request.WarehouseCode.Trim().ToUpperInvariant();
        await GetByIdAsync(id, ct);
        await EnsureNoDuplicateCodeAsync(orgId, code, id, ct);
        await EnsureDependenciesExistAsync(orgId, request.CapacityUnitId, request.ManagerUserId, ct);

        const string sql = """
            UPDATE warehouse_master
            SET warehouse_code = @WarehouseCode,
                warehouse_name = @WarehouseName,
                wdra_reg_no = @WdraRegNo,
                license_valid_till = @LicenseValidTill,
                manager_user_id = @ManagerUserId,
                contact_phone = @ContactPhone,
                address_line1 = @AddressLine1,
                address_line2 = @AddressLine2,
                city = @City,
                district = @District,
                state = @State,
                pincode = @Pincode,
                total_capacity = @TotalCapacity,
                capacity_unit_id = @CapacityUnitId,
                modified_by = @UserId
            WHERE organization_id = @OrgId AND warehouse_id = @Id;
            """;

        await _dbHelper.ExecuteAsync(sql, new
        {
            WarehouseCode = code,
            WarehouseName = request.WarehouseName.Trim(),
            WdraRegNo = request.WdraRegNo?.Trim(),
            request.LicenseValidTill,
            request.ManagerUserId,
            ContactPhone = request.ContactPhone?.Trim(),
            AddressLine1 = request.AddressLine1.Trim(),
            AddressLine2 = request.AddressLine2?.Trim(),
            City = request.City.Trim(),
            District = request.District?.Trim(),
            State = request.State.Trim(),
            Pincode = request.Pincode.Trim(),
            request.TotalCapacity,
            request.CapacityUnitId,
            UserId = _tenant.UserId,
            OrgId = orgId,
            Id = id
        }, cancellationToken: ct);

        return await GetByIdAsync(id, ct);
    }

    public async Task<WarehouseDto> UpdateStatusAsync(long id, bool isActive, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        if (!isActive)
        {
            var hasStockOrGodowns = await _dbHelper.ExecuteScalarAsync<bool>(
                """
                SELECT
                    EXISTS (SELECT 1 FROM lot_master WHERE organization_id = @OrgId AND warehouse_id = @Id AND is_cancelled = FALSE AND available_weight > 0)
                    OR EXISTS (SELECT 1 FROM godown_master WHERE organization_id = @OrgId AND warehouse_id = @Id AND is_active = TRUE);
                """,
                new { OrgId = orgId, Id = id }, cancellationToken: ct);
            if (hasStockOrGodowns)
            {
                throw new AppException("Cannot deactivate a warehouse with active stock or active godowns.");
            }
        }

        const string sql = """
            UPDATE warehouse_master SET is_active = @IsActive, modified_by = @UserId
            WHERE organization_id = @OrgId AND warehouse_id = @Id;
            """;
        var affected = await _dbHelper.ExecuteAsync(
            sql, new { IsActive = isActive, UserId = _tenant.UserId, OrgId = orgId, Id = id }, cancellationToken: ct);
        if (affected == 0) throw new NotFoundException("Warehouse not found in your organization.");
        return await GetByIdAsync(id, ct);
    }

    private async Task EnsureNoDuplicateCodeAsync(long orgId, string code, long? excludeId, CancellationToken ct)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1 FROM warehouse_master
                WHERE organization_id = @OrgId
                  AND UPPER(warehouse_code) = @Code
                  AND (@ExcludeId::BIGINT IS NULL OR warehouse_id <> @ExcludeId)
            );
            """;
        if (await _dbHelper.ExecuteScalarAsync<bool>(sql, new { OrgId = orgId, Code = code, ExcludeId = excludeId }, cancellationToken: ct))
        {
            throw new ConflictException($"Warehouse code '{code}' already exists in your organization.");
        }
    }

    private async Task EnsureDependenciesExistAsync(long orgId, long unitId, long? managerUserId, CancellationToken ct)
    {
        const string unitSql = "SELECT EXISTS (SELECT 1 FROM unit_master WHERE organization_id = @OrgId AND unit_id = @UnitId AND is_active = TRUE);";
        if (!await _dbHelper.ExecuteScalarAsync<bool>(unitSql, new { OrgId = orgId, UnitId = unitId }, cancellationToken: ct))
        {
            throw new AppException("Selected capacity unit does not exist or is inactive.");
        }

        if (managerUserId.HasValue && managerUserId.Value > 0)
        {
            const string userSql = "SELECT EXISTS (SELECT 1 FROM user_master WHERE organization_id = @OrgId AND user_id = @UserId AND is_active = TRUE);";
            if (!await _dbHelper.ExecuteScalarAsync<bool>(userSql, new { OrgId = orgId, UserId = managerUserId.Value }, cancellationToken: ct))
            {
                throw new AppException("Selected manager user does not exist in your organization.");
            }
        }
    }
}
