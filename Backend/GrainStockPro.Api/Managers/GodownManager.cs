using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

public sealed class GodownManager : IGodownManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;

    public GodownManager(IDbHelper dbHelper, ICurrentTenantService tenant)
    {
        _dbHelper = dbHelper;
        _tenant = tenant;
    }

    public async Task<PagedResult<GodownDto>> GetPagedAsync(
        string? search, long? warehouseId, bool? isActive, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var pattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";
        var orgId = _tenant.OrganizationId;

        const string countSql = """
            SELECT COUNT(*)::INT
            FROM godown_master g
            WHERE g.organization_id = @OrgId
              AND (@WarehouseId::BIGINT IS NULL OR g.warehouse_id = @WarehouseId)
              AND (@IsActive::BOOLEAN IS NULL OR g.is_active = @IsActive)
              AND (@Pattern::TEXT IS NULL OR g.godown_code ILIKE @Pattern OR g.godown_name ILIKE @Pattern);
            """;

        const string listSql = """
            SELECT g.godown_id, g.organization_id, g.warehouse_id, w.warehouse_name,
                   g.godown_code, g.godown_name, g.godown_type,
                   g.length_ft, g.width_ft, g.height_ft,
                   g.total_capacity, g.occupied_capacity, g.capacity_unit_id,
                   u.unit_code AS capacity_unit_code, g.is_fumigated, g.last_fumigation_date,
                   (SELECT COUNT(*)::INT FROM stack_master s
                    WHERE s.organization_id = g.organization_id AND s.godown_id = g.godown_id AND s.is_active = TRUE) AS stack_count,
                   g.is_active, g.created_on, g.modified_on
            FROM godown_master g
            INNER JOIN warehouse_master w ON w.organization_id = g.organization_id AND w.warehouse_id = g.warehouse_id
            INNER JOIN unit_master u ON u.organization_id = g.organization_id AND u.unit_id = g.capacity_unit_id
            WHERE g.organization_id = @OrgId
              AND (@WarehouseId::BIGINT IS NULL OR g.warehouse_id = @WarehouseId)
              AND (@IsActive::BOOLEAN IS NULL OR g.is_active = @IsActive)
              AND (@Pattern::TEXT IS NULL OR g.godown_code ILIKE @Pattern OR g.godown_name ILIKE @Pattern)
            ORDER BY w.warehouse_name ASC, g.godown_name ASC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new { OrgId = orgId, WarehouseId = warehouseId, IsActive = isActive, Pattern = pattern, PageSize = pageSize, Offset = offset };
        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<GodownDto>(listSql, param, cancellationToken: ct);
        return PagedResult<GodownDto>.Create(items, total, page, pageSize);
    }

    public Task<IReadOnlyList<LookupItemDto>> GetLookupAsync(long? warehouseId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT godown_id AS id, godown_code AS code, godown_name AS name, warehouse_id AS parent_id
            FROM godown_master
            WHERE organization_id = @OrgId
              AND is_active = TRUE
              AND (@WarehouseId::BIGINT IS NULL OR warehouse_id = @WarehouseId)
            ORDER BY godown_name;
            """;
        return _dbHelper.QueryAsync<LookupItemDto>(
            sql, new { OrgId = _tenant.OrganizationId, WarehouseId = warehouseId }, cancellationToken: ct);
    }

    public Task<string> GetNextCodeAsync(long warehouseId, CancellationToken ct = default)
        => MasterCodeGenerator.GenerateGodownCodeAsync(_dbHelper, _tenant.OrganizationId, warehouseId, null, ct);

    public async Task<GodownDto> GetByIdAsync(long id, CancellationToken ct = default)
    {
        const string sql = """
            SELECT g.godown_id, g.organization_id, g.warehouse_id, w.warehouse_name,
                   g.godown_code, g.godown_name, g.godown_type,
                   g.length_ft, g.width_ft, g.height_ft,
                   g.total_capacity, g.occupied_capacity, g.capacity_unit_id,
                   u.unit_code AS capacity_unit_code, g.is_fumigated, g.last_fumigation_date,
                   (SELECT COUNT(*)::INT FROM stack_master s
                    WHERE s.organization_id = g.organization_id AND s.godown_id = g.godown_id AND s.is_active = TRUE) AS stack_count,
                   g.is_active, g.created_on, g.modified_on
            FROM godown_master g
            INNER JOIN warehouse_master w ON w.organization_id = g.organization_id AND w.warehouse_id = g.warehouse_id
            INNER JOIN unit_master u ON u.organization_id = g.organization_id AND u.unit_id = g.capacity_unit_id
            WHERE g.organization_id = @OrgId AND g.godown_id = @Id;
            """;
        return await _dbHelper.QueryFirstOrDefaultAsync<GodownDto>(
            sql, new { OrgId = _tenant.OrganizationId, Id = id }, cancellationToken: ct)
            ?? throw new NotFoundException("Godown not found in your organization.");
    }

    public async Task<GodownDto> CreateAsync(SaveGodownRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        await EnsureDependenciesAndCapacityAsync(orgId, request.WarehouseId, request.CapacityUnitId, request.TotalCapacity, null, ct);

        var newId = await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var code = await MasterCodeGenerator.GenerateGodownCodeAsync(_dbHelper, orgId, request.WarehouseId, tx, ct);

            const string sql = """
                INSERT INTO godown_master (
                    organization_id, warehouse_id, godown_code, godown_name, godown_type,
                    length_ft, width_ft, height_ft, total_capacity, occupied_capacity,
                    capacity_unit_id, is_fumigated, last_fumigation_date, is_active, created_by
                )
                VALUES (
                    @OrgId, @WarehouseId, @GodownCode, @GodownName, @GodownType,
                    @LengthFt, @WidthFt, @HeightFt, @TotalCapacity, 0.000,
                    @CapacityUnitId, @IsFumigated, @LastFumigationDate, TRUE, @UserId
                )
                RETURNING godown_id;
                """;

            return await _dbHelper.ExecuteScalarAsync<long>(sql, new
            {
                OrgId = orgId,
                request.WarehouseId,
                GodownCode = code,
                GodownName = request.GodownName.Trim(),
                request.GodownType,
                request.LengthFt,
                request.WidthFt,
                request.HeightFt,
                request.TotalCapacity,
                request.CapacityUnitId,
                request.IsFumigated,
                request.LastFumigationDate,
                UserId = _tenant.UserId
            }, tx, cancellationToken: ct);
        }, cancellationToken: ct);

        return await GetByIdAsync(newId, ct);
    }

    public async Task<GodownDto> UpdateAsync(long id, SaveGodownRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var existing = await GetByIdAsync(id, ct);

        if (request.TotalCapacity < existing.OccupiedCapacity)
        {
            throw new AppException($"Total capacity cannot be less than occupied capacity ({existing.OccupiedCapacity:0.000}).");
        }
        if (existing.OccupiedCapacity > 0 && (request.WarehouseId != existing.WarehouseId || request.CapacityUnitId != existing.CapacityUnitId))
        {
            throw new AppException("Cannot change warehouse or capacity unit while godown has occupied stock.");
        }

        await EnsureDependenciesAndCapacityAsync(orgId, request.WarehouseId, request.CapacityUnitId, request.TotalCapacity, id, ct);
        await EnsureNoDuplicateCodeAsync(orgId, request.WarehouseId, existing.GodownCode, id, ct);

        const string sql = """
            UPDATE godown_master
            SET warehouse_id = @WarehouseId,
                godown_name = @GodownName,
                godown_type = @GodownType,
                length_ft = @LengthFt,
                width_ft = @WidthFt,
                height_ft = @HeightFt,
                total_capacity = @TotalCapacity,
                capacity_unit_id = @CapacityUnitId,
                is_fumigated = @IsFumigated,
                last_fumigation_date = @LastFumigationDate,
                modified_by = @UserId
            WHERE organization_id = @OrgId AND godown_id = @Id;
            """;

        await _dbHelper.ExecuteAsync(sql, new
        {
            request.WarehouseId,
            GodownName = request.GodownName.Trim(),
            request.GodownType,
            request.LengthFt,
            request.WidthFt,
            request.HeightFt,
            request.TotalCapacity,
            request.CapacityUnitId,
            request.IsFumigated,
            request.LastFumigationDate,
            UserId = _tenant.UserId,
            OrgId = orgId,
            Id = id
        }, cancellationToken: ct);

        return await GetByIdAsync(id, ct);
    }

    public async Task<GodownDto> UpdateStatusAsync(long id, bool isActive, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        if (!isActive)
        {
            var existing = await GetByIdAsync(id, ct);
            if (existing.OccupiedCapacity > 0)
            {
                throw new AppException($"Cannot deactivate godown '{existing.GodownCode}' while it holds {existing.OccupiedCapacity:0.000} stock.");
            }
            var activeStacks = await _dbHelper.ExecuteScalarAsync<int>(
                "SELECT COUNT(*)::INT FROM stack_master WHERE organization_id = @OrgId AND godown_id = @Id AND is_active = TRUE;",
                new { OrgId = orgId, Id = id }, cancellationToken: ct);
            if (activeStacks > 0)
            {
                throw new AppException($"Cannot deactivate godown '{existing.GodownCode}' while {activeStacks} active stack(s) exist.");
            }
        }

        const string sql = """
            UPDATE godown_master SET is_active = @IsActive, modified_by = @UserId
            WHERE organization_id = @OrgId AND godown_id = @Id;
            """;
        var affected = await _dbHelper.ExecuteAsync(
            sql, new { IsActive = isActive, UserId = _tenant.UserId, OrgId = orgId, Id = id }, cancellationToken: ct);
        if (affected == 0) throw new NotFoundException("Godown not found in your organization.");
        return await GetByIdAsync(id, ct);
    }

    private async Task EnsureDependenciesAndCapacityAsync(
        long orgId, long warehouseId, long capacityUnitId, decimal newCapacity, long? excludeGodownId, CancellationToken ct)
    {
        var wh = await _dbHelper.QueryFirstOrDefaultAsync<(decimal TotalCapacity, long CapacityUnitId, decimal WhFactor, bool IsActive)?>(
            """
            SELECT w.total_capacity, w.capacity_unit_id, u.base_factor_kg AS wh_factor, w.is_active
            FROM warehouse_master w
            JOIN unit_master u ON u.organization_id = w.organization_id AND u.unit_id = w.capacity_unit_id
            WHERE w.organization_id = @OrgId AND w.warehouse_id = @WarehouseId;
            """,
            new { OrgId = orgId, WarehouseId = warehouseId }, cancellationToken: ct);
        if (wh is null || !wh.Value.IsActive)
        {
            throw new AppException("Selected warehouse does not exist or is inactive in your organization.");
        }

        var unitFactor = await _dbHelper.ExecuteScalarAsync<decimal?>(
            "SELECT base_factor_kg FROM unit_master WHERE organization_id = @OrgId AND unit_id = @UnitId AND is_active = TRUE;",
            new { OrgId = orgId, UnitId = capacityUnitId }, cancellationToken: ct)
            ?? throw new AppException("Selected capacity unit does not exist or is inactive in your organization.");

        var siblingCapacityInKg = await _dbHelper.ExecuteScalarAsync<decimal>(
            """
            SELECT COALESCE(SUM(g.total_capacity * u.base_factor_kg), 0)
            FROM godown_master g
            JOIN unit_master u ON u.organization_id = g.organization_id AND u.unit_id = g.capacity_unit_id
            WHERE g.organization_id = @OrgId
              AND g.warehouse_id = @WarehouseId
              AND g.is_active = TRUE
              AND (@ExcludeId::BIGINT IS NULL OR g.godown_id <> @ExcludeId);
            """,
            new { OrgId = orgId, WarehouseId = warehouseId, ExcludeId = excludeGodownId }, cancellationToken: ct);

        var totalInKg = siblingCapacityInKg + (newCapacity * unitFactor);
        var warehouseMaxInKg = wh.Value.TotalCapacity * wh.Value.WhFactor;
        if (warehouseMaxInKg > 0 && totalInKg > warehouseMaxInKg)
        {
            throw new AppException("Combined godown capacities cannot exceed the parent warehouse's total capacity.");
        }
    }

    private async Task EnsureNoDuplicateCodeAsync(long orgId, long warehouseId, string code, long? excludeId, CancellationToken ct)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1 FROM godown_master
                WHERE organization_id = @OrgId
                  AND warehouse_id = @WarehouseId
                  AND UPPER(godown_code) = @Code
                  AND (@ExcludeId::BIGINT IS NULL OR godown_id <> @ExcludeId)
            );
            """;
        if (await _dbHelper.ExecuteScalarAsync<bool>(sql, new { OrgId = orgId, WarehouseId = warehouseId, Code = code, ExcludeId = excludeId }, cancellationToken: ct))
        {
            throw new ConflictException($"Godown code '{code}' already exists in the selected warehouse.");
        }
    }
}
