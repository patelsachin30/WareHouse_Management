using System.Data;
using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

public sealed class QualityTestManager : IQualityTestManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;

    public QualityTestManager(IDbHelper dbHelper, ICurrentTenantService tenant)
    {
        _dbHelper = dbHelper;
        _tenant = tenant;
    }

    public async Task<PagedResult<QualityTestDto>> GetPagedAsync(QualityTestFilterDto filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var orgId = _tenant.OrganizationId;
        var grade = string.IsNullOrWhiteSpace(filter.GradeCode) ? null : filter.GradeCode.Trim().ToUpperInvariant();

        const string whereSql = """
            WHERE q.organization_id = @OrgId
              AND (@InwardId::BIGINT IS NULL OR q.inward_id = @InwardId)
              AND (@LotId::BIGINT IS NULL OR q.lot_id = @LotId)
              AND (@GrainId::BIGINT IS NULL OR q.grain_id = @GrainId)
              AND (@GradeCode::TEXT IS NULL OR q.grade_code = @GradeCode)
              AND (@FromDate::DATE IS NULL OR q.tested_on::DATE >= @FromDate)
              AND (@ToDate::DATE IS NULL OR q.tested_on::DATE <= @ToDate)
            """;

        var countSql = $"SELECT COUNT(*)::INT FROM quality_test q {whereSql};";
        var listSql = $"""
            SELECT
                q.quality_test_id, q.organization_id, q.test_no,
                q.inward_id, i.inward_no,
                q.lot_id, lm.lot_no,
                q.grain_id, g.grain_name,
                q.unit_id, u.unit_code,
                q.sample_code, q.sample_weight,
                q.moisture_pct, q.foreign_matter_pct, q.damaged_grain_pct,
                q.broken_grain_pct, q.weevilled_grain_pct, q.shrivelled_pct, q.oil_content_pct,
                q.odour_status, q.live_infestation, q.grade_code, q.test_result,
                COALESCE(q.inspector_name, usr.full_name) AS inspector_name,
                q.tested_on, q.remarks, q.approval_status, q.is_cancelled, q.created_on
            FROM quality_test q
            INNER JOIN inward_transaction i ON i.organization_id = q.organization_id AND i.inward_id = q.inward_id
            LEFT JOIN lot_master lm ON lm.organization_id = q.organization_id AND lm.lot_id = q.lot_id
            INNER JOIN grain_master g ON g.organization_id = q.organization_id AND g.grain_id = q.grain_id
            INNER JOIN unit_master u ON u.organization_id = q.organization_id AND u.unit_id = q.unit_id
            LEFT JOIN user_master usr ON usr.organization_id = q.organization_id AND usr.user_id = q.tested_by
            {whereSql}
            ORDER BY q.tested_on DESC, q.quality_test_id DESC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new
        {
            OrgId = orgId,
            filter.InwardId,
            filter.LotId,
            filter.GrainId,
            GradeCode = grade,
            filter.FromDate,
            filter.ToDate,
            PageSize = pageSize,
            Offset = offset
        };

        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<QualityTestDto>(listSql, param, cancellationToken: ct);
        return PagedResult<QualityTestDto>.Create(items, total, page, pageSize);
    }

    public async Task<QualityTestDto> GetByIdAsync(long id, CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                q.quality_test_id, q.organization_id, q.test_no,
                q.inward_id, i.inward_no,
                q.lot_id, lm.lot_no,
                q.grain_id, g.grain_name,
                q.unit_id, u.unit_code,
                q.sample_code, q.sample_weight,
                q.moisture_pct, q.foreign_matter_pct, q.damaged_grain_pct,
                q.broken_grain_pct, q.weevilled_grain_pct, q.shrivelled_pct, q.oil_content_pct,
                q.odour_status, q.live_infestation, q.grade_code, q.test_result,
                COALESCE(q.inspector_name, usr.full_name) AS inspector_name,
                q.tested_on, q.remarks, q.approval_status, q.is_cancelled, q.created_on
            FROM quality_test q
            INNER JOIN inward_transaction i ON i.organization_id = q.organization_id AND i.inward_id = q.inward_id
            LEFT JOIN lot_master lm ON lm.organization_id = q.organization_id AND lm.lot_id = q.lot_id
            INNER JOIN grain_master g ON g.organization_id = q.organization_id AND g.grain_id = q.grain_id
            INNER JOIN unit_master u ON u.organization_id = q.organization_id AND u.unit_id = q.unit_id
            LEFT JOIN user_master usr ON usr.organization_id = q.organization_id AND usr.user_id = q.tested_by
            WHERE q.organization_id = @OrgId AND q.quality_test_id = @Id;
            """;

        return await _dbHelper.QueryFirstOrDefaultAsync<QualityTestDto>(
            sql, new { OrgId = _tenant.OrganizationId, Id = id }, cancellationToken: ct)
            ?? throw new NotFoundException("Quality inspection record not found.");
    }

    public async Task<QualityTestDto> CreateAsync(SaveQualityTestRequestDto request, CancellationToken ct = default)
    {
        var totalDefectPct = request.MoisturePct + request.ForeignMatterPct + request.DamagedGrainPct +
                             request.BrokenGrainPct + request.WeevilledGrainPct + request.ShrivelledPct;
        if (totalDefectPct > 100m)
        {
            throw new AppException($"Total defect & moisture percentages ({totalDefectPct:0.00}%) cannot exceed 100%.");
        }
        if (request.TestResult == "PASS" && request.LiveInfestation)
        {
            throw new AppException("A grain sample with live infestation cannot be marked PASS. Mark CONDITIONAL_PASS or FAIL.");
        }

        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        var newId = await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            const string inwardSql = """
                SELECT grain_id, unit_id, inward_status, is_cancelled
                FROM inward_transaction
                WHERE organization_id = @OrgId AND inward_id = @InwardId
                FOR UPDATE;
                """;
            var inward = await _dbHelper.QueryFirstOrDefaultAsync<(long GrainId, long UnitId, string InwardStatus, bool IsCancelled)?>(
                inwardSql, new { OrgId = orgId, request.InwardId }, tx, cancellationToken: ct)
                ?? throw new NotFoundException("Inward entry not found in your organization.");

            if (inward.IsCancelled) throw new AppException("Cannot inspect a cancelled inward entry.");

            if (request.LotId.HasValue)
            {
                var lotOk = await _dbHelper.ExecuteScalarAsync<bool>(
                    "SELECT EXISTS (SELECT 1 FROM lot_master WHERE organization_id = @OrgId AND lot_id = @LotId AND inward_id = @InwardId AND is_cancelled = FALSE);",
                    new { OrgId = orgId, request.LotId, request.InwardId }, tx, cancellationToken: ct);
                if (!lotOk) throw new AppException("Selected lot does not belong to this inward entry.");
            }

            var testNo = await GenerateTestNoAsync(orgId, request.InspectionDate.Year, tx, ct);

            const string insertSql = """
                INSERT INTO quality_test (
                    organization_id, test_no, inward_id, lot_id, grain_id,
                    sample_code, sample_weight, unit_id,
                    moisture_pct, foreign_matter_pct, damaged_grain_pct,
                    broken_grain_pct, weevilled_grain_pct, shrivelled_pct, oil_content_pct,
                    odour_status, live_infestation, grade_code, test_result,
                    inspector_name, tested_by, tested_on, remarks,
                    approval_status, approved_by, approved_on, created_by
                )
                VALUES (
                    @OrgId, @TestNo, @InwardId, @LotId, @GrainId,
                    @SampleCode, @SampleWeight, @UnitId,
                    @MoisturePct, @ForeignMatterPct, @DamagedGrainPct,
                    @BrokenGrainPct, @WeevilledGrainPct, @ShrivelledPct, @OilContentPct,
                    @OdourStatus, @LiveInfestation, @GradeCode, @TestResult,
                    @InspectorName, @UserId, @TestedOn, @Remarks,
                    'APPROVED', @UserId, NOW(), @UserId
                )
                RETURNING quality_test_id;
                """;

            var id = await _dbHelper.ExecuteScalarAsync<long>(insertSql, new
            {
                OrgId = orgId,
                TestNo = testNo,
                request.InwardId,
                request.LotId,
                inward.GrainId,
                SampleCode = request.SampleCode?.Trim(),
                request.SampleWeight,
                inward.UnitId,
                request.MoisturePct,
                request.ForeignMatterPct,
                request.DamagedGrainPct,
                request.BrokenGrainPct,
                request.WeevilledGrainPct,
                request.ShrivelledPct,
                request.OilContentPct,
                request.OdourStatus,
                request.LiveInfestation,
                request.GradeCode,
                request.TestResult,
                InspectorName = request.InspectorName.Trim(),
                UserId = userId,
                TestedOn = request.InspectionDate,
                Remarks = request.Remarks?.Trim()
            }, tx, cancellationToken: ct);

            // Advance inward status to QUALITY_CHECKED if it was WEIGHED and passed inspection
            if (inward.InwardStatus == "WEIGHED" && request.TestResult is "PASS" or "CONDITIONAL_PASS")
            {
                await _dbHelper.ExecuteAsync(
                    "UPDATE inward_transaction SET inward_status = 'QUALITY_CHECKED', modified_by = @UserId WHERE organization_id = @OrgId AND inward_id = @InwardId;",
                    new { UserId = userId, OrgId = orgId, request.InwardId }, tx, cancellationToken: ct);
            }

            // Update lot moisture & grade if linked to a specific lot
            if (request.LotId.HasValue && request.TestResult is "PASS" or "CONDITIONAL_PASS")
            {
                await _dbHelper.ExecuteAsync(
                    "UPDATE lot_master SET moisture_pct = @MoisturePct, grade_code = @GradeCode, modified_by = @UserId WHERE organization_id = @OrgId AND lot_id = @LotId;",
                    new { request.MoisturePct, request.GradeCode, UserId = userId, OrgId = orgId, request.LotId }, tx, cancellationToken: ct);
            }

            return id;
        }, cancellationToken: ct);

        return await GetByIdAsync(newId, ct);
    }

    private async Task<string> GenerateTestNoAsync(long orgId, int year, IDbTransaction tx, CancellationToken ct)
    {
        await _dbHelper.ExecuteAsync(
            "SELECT pg_advisory_xact_lock(@LockKey);",
            new { LockKey = (orgId * 100000L) + 20000L + year }, tx, cancellationToken: ct);

        var prefix = $"QT-{year}-";
        var next = await _dbHelper.ExecuteScalarAsync<int>("""
            SELECT COALESCE(MAX(CAST(SPLIT_PART(test_no, '-', 3) AS INT)), 0) + 1
            FROM quality_test
            WHERE organization_id = @OrgId
              AND test_no LIKE @Prefix
              AND SPLIT_PART(test_no, '-', 3) ~ '^[0-9]+$';
            """, new { OrgId = orgId, Prefix = $"{prefix}%" }, tx, cancellationToken: ct);

        return $"{prefix}{next:D6}";
    }
}
