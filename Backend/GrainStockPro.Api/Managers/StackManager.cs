using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

public sealed class StackManager : IStackManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;

    public StackManager(IDbHelper dbHelper, ICurrentTenantService tenant)
    {
        _dbHelper = dbHelper;
        _tenant = tenant;
    }

    public async Task<PagedResult<StackDto>> GetPagedAsync(
        string? search, long? warehouseId, long? godownId, bool? isActive, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var pattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";
        var orgId = _tenant.OrganizationId;

        const string countSql = """
            SELECT COUNT(*)::INT
            FROM stack_master s
            WHERE s.organization_id = @OrgId
              AND (@WarehouseId::BIGINT IS NULL OR s.warehouse_id = @WarehouseId)
              AND (@GodownId::BIGINT IS NULL OR s.godown_id = @GodownId)
              AND (@IsActive::BOOLEAN IS NULL OR s.is_active = @IsActive)
              AND (@Pattern::TEXT IS NULL OR s.stack_code ILIKE @Pattern OR s.stack_name ILIKE @Pattern);
            """;

        const string listSql = """
            SELECT s.stack_id, s.organization_id, s.warehouse_id, w.warehouse_name,
                   s.godown_id, g.godown_name, s.stack_code, s.stack_name,
                   s.row_no, s.column_no, s.max_bags, s.max_weight,
                   s.current_bags, s.current_weight, s.capacity_unit_id,
                   u.unit_code AS capacity_unit_code, s.stack_status, s.is_active,
                   s.created_on, s.modified_on
            FROM stack_master s
            INNER JOIN warehouse_master w ON w.organization_id = s.organization_id AND w.warehouse_id = s.warehouse_id
            INNER JOIN godown_master g ON g.organization_id = s.organization_id AND g.godown_id = s.godown_id
            INNER JOIN unit_master u ON u.organization_id = s.organization_id AND u.unit_id = s.capacity_unit_id
            WHERE s.organization_id = @OrgId
              AND (@WarehouseId::BIGINT IS NULL OR s.warehouse_id = @WarehouseId)
              AND (@GodownId::BIGINT IS NULL OR s.godown_id = @GodownId)
              AND (@IsActive::BOOLEAN IS NULL OR s.is_active = @IsActive)
              AND (@Pattern::TEXT IS NULL OR s.stack_code ILIKE @Pattern OR s.stack_name ILIKE @Pattern)
            ORDER BY w.warehouse_name ASC, g.godown_name ASC, s.stack_code ASC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new { OrgId = orgId, WarehouseId = warehouseId, GodownId = godownId, IsActive = isActive, Pattern = pattern, PageSize = pageSize, Offset = offset };
        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<StackDto>(listSql, param, cancellationToken: ct);
        return PagedResult<StackDto>.Create(items, total, page, pageSize);
    }

    public Task<IReadOnlyList<LookupItemDto>> GetLookupAsync(long? godownId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT stack_id AS id, stack_code AS code, stack_name AS name, godown_id AS parent_id
            FROM stack_master
            WHERE organization_id = @OrgId
              AND is_active = TRUE
              AND (@GodownId::BIGINT IS NULL OR godown_id = @GodownId)
            ORDER BY stack_code;
            """;
        return _dbHelper.QueryAsync<LookupItemDto>(
            sql, new { OrgId = _tenant.OrganizationId, GodownId = godownId }, cancellationToken: ct);
    }

    public Task<string> GetNextCodeAsync(long godownId, CancellationToken ct = default)
        => MasterCodeGenerator.GenerateStackCodeAsync(_dbHelper, _tenant.OrganizationId, godownId, null, ct);

    public async Task<StackDto> GetByIdAsync(long id, CancellationToken ct = default)
    {
        const string sql = """
            SELECT s.stack_id, s.organization_id, s.warehouse_id, w.warehouse_name,
                   s.godown_id, g.godown_name, s.stack_code, s.stack_name,
                   s.row_no, s.column_no, s.max_bags, s.max_weight,
                   s.current_bags, s.current_weight, s.capacity_unit_id,
                   u.unit_code AS capacity_unit_code, s.stack_status, s.is_active,
                   s.created_on, s.modified_on
            FROM stack_master s
            INNER JOIN warehouse_master w ON w.organization_id = s.organization_id AND w.warehouse_id = s.warehouse_id
            INNER JOIN godown_master g ON g.organization_id = s.organization_id AND g.godown_id = s.godown_id
            INNER JOIN unit_master u ON u.organization_id = s.organization_id AND u.unit_id = s.capacity_unit_id
            WHERE s.organization_id = @OrgId AND s.stack_id = @Id;
            """;
        return await _dbHelper.QueryFirstOrDefaultAsync<StackDto>(
            sql, new { OrgId = _tenant.OrganizationId, Id = id }, cancellationToken: ct)
            ?? throw new NotFoundException("Stack not found in your organization.");
    }

    public async Task<StackDto> CreateAsync(SaveStackRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        if (request.StackStatus is "FULL" or "PARTIAL")
        {
            throw new AppException("A new empty stack cannot be initialized with status FULL or PARTIAL.");
        }
        await EnsureHierarchyAndCapacityAsync(orgId, request.WarehouseId, request.GodownId, request.CapacityUnitId, request.MaxWeight, null, ct);

        var newId = await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var code = await MasterCodeGenerator.GenerateStackCodeAsync(_dbHelper, orgId, request.GodownId, tx, ct);

            const string sql = """
                INSERT INTO stack_master (
                    organization_id, warehouse_id, godown_id, stack_code, stack_name,
                    row_no, column_no, max_bags, max_weight, current_bags, current_weight,
                    capacity_unit_id, stack_status, is_active, created_by
                )
                VALUES (
                    @OrgId, @WarehouseId, @GodownId, @StackCode, @StackName,
                    @RowNo, @ColumnNo, @MaxBags, @MaxWeight, 0, 0.000,
                    @CapacityUnitId, @StackStatus, TRUE, @UserId
                )
                RETURNING stack_id;
                """;

            return await _dbHelper.ExecuteScalarAsync<long>(sql, new
            {
                OrgId = orgId,
                request.WarehouseId,
                request.GodownId,
                StackCode = code,
                StackName = request.StackName.Trim(),
                RowNo = request.RowNo?.Trim(),
                ColumnNo = request.ColumnNo?.Trim(),
                request.MaxBags,
                request.MaxWeight,
                request.CapacityUnitId,
                request.StackStatus,
                UserId = _tenant.UserId
            }, tx, cancellationToken: ct);
        }, cancellationToken: ct);

        return await GetByIdAsync(newId, ct);
    }

    public async Task<StackDto> UpdateAsync(long id, SaveStackRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var existing = await GetByIdAsync(id, ct);

        if (request.MaxBags < existing.CurrentBags)
        {
            throw new AppException($"Max bags cannot be less than current bags ({existing.CurrentBags}).");
        }
        if (request.MaxWeight < existing.CurrentWeight)
        {
            throw new AppException($"Max weight cannot be less than current weight ({existing.CurrentWeight:0.000}).");
        }
        if (existing.CurrentWeight > 0 && (request.WarehouseId != existing.WarehouseId || request.GodownId != existing.GodownId || request.CapacityUnitId != existing.CapacityUnitId))
        {
            throw new AppException("Cannot change warehouse, godown, or capacity unit while stack holds stock.");
        }
        if (existing.CurrentWeight > 0 && request.StackStatus == "EMPTY")
        {
            throw new AppException("Cannot mark a stack as EMPTY while it holds stock.");
        }

        await EnsureHierarchyAndCapacityAsync(orgId, request.WarehouseId, request.GodownId, request.CapacityUnitId, request.MaxWeight, id, ct);
        await EnsureNoDuplicateCodeAsync(orgId, request.GodownId, existing.StackCode, id, ct);

        const string sql = """
            UPDATE stack_master
            SET warehouse_id = @WarehouseId,
                godown_id = @GodownId,
                stack_name = @StackName,
                row_no = @RowNo,
                column_no = @ColumnNo,
                max_bags = @MaxBags,
                max_weight = @MaxWeight,
                capacity_unit_id = @CapacityUnitId,
                stack_status = @StackStatus,
                modified_by = @UserId
            WHERE organization_id = @OrgId AND stack_id = @Id;
            """;

        await _dbHelper.ExecuteAsync(sql, new
        {
            request.WarehouseId,
            request.GodownId,
            StackName = request.StackName.Trim(),
            RowNo = request.RowNo?.Trim(),
            ColumnNo = request.ColumnNo?.Trim(),
            request.MaxBags,
            request.MaxWeight,
            request.CapacityUnitId,
            request.StackStatus,
            UserId = _tenant.UserId,
            OrgId = orgId,
            Id = id
        }, cancellationToken: ct);

        return await GetByIdAsync(id, ct);
    }

    public async Task<StackDto> UpdateStatusAsync(long id, bool isActive, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        if (!isActive)
        {
            var existing = await GetByIdAsync(id, ct);
            if (existing.CurrentWeight > 0 || existing.CurrentBags > 0)
            {
                throw new AppException($"Cannot deactivate stack '{existing.StackCode}' while it holds {existing.CurrentWeight:0.000} stock.");
            }
        }

        const string sql = """
            UPDATE stack_master SET is_active = @IsActive, modified_by = @UserId
            WHERE organization_id = @OrgId AND stack_id = @Id;
            """;
        var affected = await _dbHelper.ExecuteAsync(
            sql, new { IsActive = isActive, UserId = _tenant.UserId, OrgId = orgId, Id = id }, cancellationToken: ct);
        if (affected == 0) throw new NotFoundException("Stack not found in your organization.");
        return await GetByIdAsync(id, ct);
    }

    private async Task EnsureHierarchyAndCapacityAsync(
        long orgId, long warehouseId, long godownId, long capacityUnitId, decimal maxWeight, long? excludeStackId, CancellationToken ct)
    {
        var godown = await _dbHelper.QueryFirstOrDefaultAsync<(decimal TotalCapacity, decimal GdFactor, bool IsActive)?>(
            """
            SELECT g.total_capacity, u.base_factor_kg AS gd_factor, g.is_active
            FROM godown_master g
            JOIN unit_master u ON u.organization_id = g.organization_id AND u.unit_id = g.capacity_unit_id
            WHERE g.organization_id = @OrgId AND g.warehouse_id = @WarehouseId AND g.godown_id = @GodownId;
            """,
            new { OrgId = orgId, WarehouseId = warehouseId, GodownId = godownId }, cancellationToken: ct);
        if (godown is null || !godown.Value.IsActive)
        {
            throw new AppException("Selected godown does not belong to the specified warehouse or is inactive.");
        }

        var unitFactor = await _dbHelper.ExecuteScalarAsync<decimal?>(
            "SELECT base_factor_kg FROM unit_master WHERE organization_id = @OrgId AND unit_id = @UnitId AND is_active = TRUE;",
            new { OrgId = orgId, UnitId = capacityUnitId }, cancellationToken: ct)
            ?? throw new AppException("Selected capacity unit does not exist or is inactive in your organization.");

        var siblingKg = await _dbHelper.ExecuteScalarAsync<decimal>(
            """
            SELECT COALESCE(SUM(s.max_weight * u.base_factor_kg), 0)
            FROM stack_master s
            JOIN unit_master u ON u.organization_id = s.organization_id AND u.unit_id = s.capacity_unit_id
            WHERE s.organization_id = @OrgId
              AND s.godown_id = @GodownId
              AND s.is_active = TRUE
              AND (@ExcludeId::BIGINT IS NULL OR s.stack_id <> @ExcludeId);
            """,
            new { OrgId = orgId, GodownId = godownId, ExcludeId = excludeStackId }, cancellationToken: ct);

        var totalKg = siblingKg + (maxWeight * unitFactor);
        var godownMaxKg = godown.Value.TotalCapacity * godown.Value.GdFactor;
        if (godownMaxKg > 0 && totalKg > godownMaxKg)
        {
            throw new AppException("Combined stack capacities cannot exceed the parent godown's total capacity.");
        }
    }

    private async Task EnsureNoDuplicateCodeAsync(long orgId, long godownId, string code, long? excludeId, CancellationToken ct)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1 FROM stack_master
                WHERE organization_id = @OrgId
                  AND godown_id = @GodownId
                  AND UPPER(stack_code) = @Code
                  AND (@ExcludeId::BIGINT IS NULL OR stack_id <> @ExcludeId)
            );
            """;
        if (await _dbHelper.ExecuteScalarAsync<bool>(sql, new { OrgId = orgId, GodownId = godownId, Code = code, ExcludeId = excludeId }, cancellationToken: ct))
        {
            throw new ConflictException($"Stack code '{code}' already exists in the selected godown.");
        }
    }
}
