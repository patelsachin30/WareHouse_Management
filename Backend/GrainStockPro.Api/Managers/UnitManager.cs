using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

public sealed class UnitManager : IUnitManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;

    public UnitManager(IDbHelper dbHelper, ICurrentTenantService tenant)
    {
        _dbHelper = dbHelper;
        _tenant = tenant;
    }

    public async Task<PagedResult<UnitDto>> GetPagedAsync(
        string? search, bool? isActive, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var pattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";
        var orgId = _tenant.OrganizationId;

        const string countSql = """
            SELECT COUNT(*)::INT
            FROM unit_master
            WHERE organization_id = @OrgId
              AND (@IsActive::BOOLEAN IS NULL OR is_active = @IsActive)
              AND (@Pattern::TEXT IS NULL OR unit_code ILIKE @Pattern OR unit_name ILIKE @Pattern);
            """;

        const string listSql = """
            SELECT unit_id, organization_id, unit_code, unit_name, unit_category,
                   base_factor_kg, decimal_places, is_base_unit, is_active, created_on, modified_on
            FROM unit_master
            WHERE organization_id = @OrgId
              AND (@IsActive::BOOLEAN IS NULL OR is_active = @IsActive)
              AND (@Pattern::TEXT IS NULL OR unit_code ILIKE @Pattern OR unit_name ILIKE @Pattern)
            ORDER BY is_base_unit DESC, unit_name ASC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new { OrgId = orgId, IsActive = isActive, Pattern = pattern, PageSize = pageSize, Offset = offset };
        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<UnitDto>(listSql, param, cancellationToken: ct);
        return PagedResult<UnitDto>.Create(items, total, page, pageSize);
    }

    public Task<IReadOnlyList<LookupItemDto>> GetLookupAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT unit_id AS id, unit_code AS code, unit_name AS name
            FROM unit_master
            WHERE organization_id = @OrgId AND is_active = TRUE
            ORDER BY is_base_unit DESC, unit_name;
            """;
        return _dbHelper.QueryAsync<LookupItemDto>(sql, new { OrgId = _tenant.OrganizationId }, cancellationToken: ct);
    }

    public async Task<UnitDto> GetByIdAsync(long id, CancellationToken ct = default)
    {
        const string sql = """
            SELECT unit_id, organization_id, unit_code, unit_name, unit_category,
                   base_factor_kg, decimal_places, is_base_unit, is_active, created_on, modified_on
            FROM unit_master
            WHERE organization_id = @OrgId AND unit_id = @Id;
            """;
        return await _dbHelper.QueryFirstOrDefaultAsync<UnitDto>(
            sql, new { OrgId = _tenant.OrganizationId, Id = id }, cancellationToken: ct)
            ?? throw new NotFoundException("Unit not found in your organization.");
    }

    public async Task<UnitDto> CreateAsync(SaveUnitRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var code = request.UnitCode.Trim().ToUpperInvariant();
        await EnsureNoDuplicateCodeAsync(orgId, code, null, ct);

        const string sql = """
            INSERT INTO unit_master (
                organization_id, unit_code, unit_name, unit_category,
                base_factor_kg, decimal_places, is_base_unit, is_active, created_by
            )
            VALUES (
                @OrgId, @UnitCode, @UnitName, @UnitCategory,
                @BaseFactorKg, @DecimalPlaces, @IsBaseUnit, TRUE, @UserId
            )
            RETURNING unit_id;
            """;

        var newId = await _dbHelper.ExecuteScalarAsync<long>(sql, new
        {
            OrgId = orgId,
            UnitCode = code,
            UnitName = request.UnitName.Trim(),
            request.UnitCategory,
            request.BaseFactorKg,
            request.DecimalPlaces,
            request.IsBaseUnit,
            UserId = _tenant.UserId
        }, cancellationToken: ct);

        return await GetByIdAsync(newId, ct);
    }

    public async Task<UnitDto> UpdateAsync(long id, SaveUnitRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var code = request.UnitCode.Trim().ToUpperInvariant();
        await GetByIdAsync(id, ct);
        await EnsureNoDuplicateCodeAsync(orgId, code, id, ct);

        const string sql = """
            UPDATE unit_master
            SET unit_code = @UnitCode,
                unit_name = @UnitName,
                unit_category = @UnitCategory,
                base_factor_kg = @BaseFactorKg,
                decimal_places = @DecimalPlaces,
                is_base_unit = @IsBaseUnit,
                modified_by = @UserId
            WHERE organization_id = @OrgId AND unit_id = @Id;
            """;

        await _dbHelper.ExecuteAsync(sql, new
        {
            UnitCode = code,
            UnitName = request.UnitName.Trim(),
            request.UnitCategory,
            request.BaseFactorKg,
            request.DecimalPlaces,
            request.IsBaseUnit,
            UserId = _tenant.UserId,
            OrgId = orgId,
            Id = id
        }, cancellationToken: ct);

        return await GetByIdAsync(id, ct);
    }

    public async Task<UnitDto> UpdateStatusAsync(long id, bool isActive, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE unit_master
            SET is_active = @IsActive, modified_by = @UserId
            WHERE organization_id = @OrgId AND unit_id = @Id;
            """;
        var affected = await _dbHelper.ExecuteAsync(
            sql, new { IsActive = isActive, UserId = _tenant.UserId, OrgId = _tenant.OrganizationId, Id = id }, cancellationToken: ct);
        if (affected == 0) throw new NotFoundException("Unit not found in your organization.");
        return await GetByIdAsync(id, ct);
    }

    private async Task EnsureNoDuplicateCodeAsync(long orgId, string code, long? excludeId, CancellationToken ct)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1 FROM unit_master
                WHERE organization_id = @OrgId
                  AND UPPER(unit_code) = @Code
                  AND (@ExcludeId::BIGINT IS NULL OR unit_id <> @ExcludeId)
            );
            """;
        if (await _dbHelper.ExecuteScalarAsync<bool>(sql, new { OrgId = orgId, Code = code, ExcludeId = excludeId }, cancellationToken: ct))
        {
            throw new ConflictException($"Unit code '{code}' already exists in your organization.");
        }
    }
}
