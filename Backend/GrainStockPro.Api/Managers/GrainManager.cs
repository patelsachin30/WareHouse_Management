using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

public sealed class GrainManager : IGrainManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;

    public GrainManager(IDbHelper dbHelper, ICurrentTenantService tenant)
    {
        _dbHelper = dbHelper;
        _tenant = tenant;
    }

    public async Task<PagedResult<GrainDto>> GetPagedAsync(
        string? search, bool? isActive, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var pattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";
        var orgId = _tenant.OrganizationId;

        const string countSql = """
            SELECT COUNT(*)::INT
            FROM grain_master g
            WHERE g.organization_id = @OrgId
              AND (@IsActive::BOOLEAN IS NULL OR g.is_active = @IsActive)
              AND (@Pattern::TEXT IS NULL OR g.grain_code ILIKE @Pattern OR g.grain_name ILIKE @Pattern OR COALESCE(g.variety_name, '') ILIKE @Pattern);
            """;

        const string listSql = """
            SELECT g.grain_id, g.organization_id, g.grain_code, g.grain_name, g.variety_name, g.hsn_code,
                   g.default_unit_id, u.unit_code AS default_unit_code, u.unit_name AS default_unit_name,
                   g.standard_bag_weight, g.max_allowed_moisture_pct, g.max_foreign_matter_pct,
                   g.max_damaged_grain_pct, g.default_monthly_rate, g.gst_pct, g.shelf_life_days,
                   g.is_active, g.created_on, g.modified_on
            FROM grain_master g
            INNER JOIN unit_master u ON u.organization_id = g.organization_id AND u.unit_id = g.default_unit_id
            WHERE g.organization_id = @OrgId
              AND (@IsActive::BOOLEAN IS NULL OR g.is_active = @IsActive)
              AND (@Pattern::TEXT IS NULL OR g.grain_code ILIKE @Pattern OR g.grain_name ILIKE @Pattern OR COALESCE(g.variety_name, '') ILIKE @Pattern)
            ORDER BY g.grain_name ASC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new { OrgId = orgId, IsActive = isActive, Pattern = pattern, PageSize = pageSize, Offset = offset };
        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<GrainDto>(listSql, param, cancellationToken: ct);
        return PagedResult<GrainDto>.Create(items, total, page, pageSize);
    }

    public Task<IReadOnlyList<LookupItemDto>> GetLookupAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT grain_id AS id, grain_code AS code, grain_name AS name
            FROM grain_master
            WHERE organization_id = @OrgId AND is_active = TRUE
            ORDER BY grain_name;
            """;
        return _dbHelper.QueryAsync<LookupItemDto>(sql, new { OrgId = _tenant.OrganizationId }, cancellationToken: ct);
    }

    public Task<string> GetNextCodeAsync(CancellationToken ct = default)
        => MasterCodeGenerator.GenerateGrainCodeAsync(_dbHelper, _tenant.OrganizationId, null, ct);

    public async Task<GrainDto> GetByIdAsync(long id, CancellationToken ct = default)
    {
        const string sql = """
            SELECT g.grain_id, g.organization_id, g.grain_code, g.grain_name, g.variety_name, g.hsn_code,
                   g.default_unit_id, u.unit_code AS default_unit_code, u.unit_name AS default_unit_name,
                   g.standard_bag_weight, g.max_allowed_moisture_pct, g.max_foreign_matter_pct,
                   g.max_damaged_grain_pct, g.default_monthly_rate, g.gst_pct, g.shelf_life_days,
                   g.is_active, g.created_on, g.modified_on
            FROM grain_master g
            INNER JOIN unit_master u ON u.organization_id = g.organization_id AND u.unit_id = g.default_unit_id
            WHERE g.organization_id = @OrgId AND g.grain_id = @Id;
            """;
        return await _dbHelper.QueryFirstOrDefaultAsync<GrainDto>(
            sql, new { OrgId = _tenant.OrganizationId, Id = id }, cancellationToken: ct)
            ?? throw new NotFoundException("Grain commodity not found in your organization.");
    }

    public async Task<GrainDto> CreateAsync(SaveGrainRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var name = request.GrainName.Trim();

        await EnsureUnitExistsAsync(orgId, request.DefaultUnitId, ct);
        await EnsureNoDuplicateNameAsync(orgId, name, null, ct);

        var newId = await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var code = await MasterCodeGenerator.GenerateGrainCodeAsync(_dbHelper, orgId, tx, ct);

            const string sql = """
                INSERT INTO grain_master (
                    organization_id, grain_code, grain_name, variety_name, hsn_code, default_unit_id,
                    standard_bag_weight, max_allowed_moisture_pct, max_foreign_matter_pct,
                    max_damaged_grain_pct, default_monthly_rate, gst_pct, shelf_life_days, is_active, created_by
                )
                VALUES (
                    @OrgId, @GrainCode, @GrainName, @VarietyName, @HsnCode, @DefaultUnitId,
                    @StandardBagWeight, @MaxAllowedMoisturePct, @MaxForeignMatterPct,
                    @MaxDamagedGrainPct, @DefaultMonthlyRate, @GstPct, @ShelfLifeDays, TRUE, @UserId
                )
                RETURNING grain_id;
                """;

            return await _dbHelper.ExecuteScalarAsync<long>(sql, new
            {
                OrgId = orgId,
                GrainCode = code,
                GrainName = name,
                VarietyName = request.VarietyName?.Trim(),
                HsnCode = request.HsnCode?.Trim(),
                request.DefaultUnitId,
                request.StandardBagWeight,
                request.MaxAllowedMoisturePct,
                request.MaxForeignMatterPct,
                request.MaxDamagedGrainPct,
                request.DefaultMonthlyRate,
                request.GstPct,
                request.ShelfLifeDays,
                UserId = _tenant.UserId
            }, tx, cancellationToken: ct);
        }, cancellationToken: ct);

        return await GetByIdAsync(newId, ct);
    }

    public async Task<GrainDto> UpdateAsync(long id, SaveGrainRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var name = request.GrainName.Trim();

        await GetByIdAsync(id, ct);
        await EnsureUnitExistsAsync(orgId, request.DefaultUnitId, ct);
        await EnsureNoDuplicateNameAsync(orgId, name, id, ct);

        const string sql = """
            UPDATE grain_master
            SET grain_name = @GrainName,
                variety_name = @VarietyName,
                hsn_code = @HsnCode,
                default_unit_id = @DefaultUnitId,
                standard_bag_weight = @StandardBagWeight,
                max_allowed_moisture_pct = @MaxAllowedMoisturePct,
                max_foreign_matter_pct = @MaxForeignMatterPct,
                max_damaged_grain_pct = @MaxDamagedGrainPct,
                default_monthly_rate = @DefaultMonthlyRate,
                gst_pct = @GstPct,
                shelf_life_days = @ShelfLifeDays,
                modified_by = @UserId
            WHERE organization_id = @OrgId AND grain_id = @Id;
            """;

        await _dbHelper.ExecuteAsync(sql, new
        {
            GrainName = name,
            VarietyName = request.VarietyName?.Trim(),
            HsnCode = request.HsnCode?.Trim(),
            request.DefaultUnitId,
            request.StandardBagWeight,
            request.MaxAllowedMoisturePct,
            request.MaxForeignMatterPct,
            request.MaxDamagedGrainPct,
            request.DefaultMonthlyRate,
            request.GstPct,
            request.ShelfLifeDays,
            UserId = _tenant.UserId,
            OrgId = orgId,
            Id = id
        }, cancellationToken: ct);

        return await GetByIdAsync(id, ct);
    }

    public async Task<GrainDto> UpdateStatusAsync(long id, bool isActive, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        if (!isActive)
        {
            var hasActiveLots = await _dbHelper.ExecuteScalarAsync<bool>(
                "SELECT EXISTS (SELECT 1 FROM lot_master WHERE organization_id = @OrgId AND grain_id = @Id AND is_cancelled = FALSE AND available_weight > 0);",
                new { OrgId = orgId, Id = id }, cancellationToken: ct);
            if (hasActiveLots)
            {
                throw new AppException("Cannot deactivate a grain commodity that has active stock in lots.");
            }
        }

        const string sql = """
            UPDATE grain_master SET is_active = @IsActive, modified_by = @UserId
            WHERE organization_id = @OrgId AND grain_id = @Id;
            """;
        var affected = await _dbHelper.ExecuteAsync(
            sql, new { IsActive = isActive, UserId = _tenant.UserId, OrgId = orgId, Id = id }, cancellationToken: ct);
        if (affected == 0) throw new NotFoundException("Grain commodity not found in your organization.");
        return await GetByIdAsync(id, ct);
    }

    private async Task EnsureUnitExistsAsync(long orgId, long unitId, CancellationToken ct)
    {
        const string sql = "SELECT EXISTS (SELECT 1 FROM unit_master WHERE organization_id = @OrgId AND unit_id = @UnitId AND is_active = TRUE);";
        if (!await _dbHelper.ExecuteScalarAsync<bool>(sql, new { OrgId = orgId, UnitId = unitId }, cancellationToken: ct))
        {
            throw new AppException("Selected default unit does not exist or is inactive.");
        }
    }

    private async Task EnsureNoDuplicateNameAsync(long orgId, string name, long? excludeId, CancellationToken ct)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM grain_master
                WHERE organization_id = @OrgId
                  AND LOWER(grain_name) = LOWER(@Name)
                  AND (@ExcludeId::BIGINT IS NULL OR grain_id <> @ExcludeId)
            );
            """;
        if (await _dbHelper.ExecuteScalarAsync<bool>(sql, new { OrgId = orgId, Name = name, ExcludeId = excludeId }, cancellationToken: ct))
        {
            throw new ConflictException($"Grain with name '{name}' already exists in your organization.");
        }
    }
}
