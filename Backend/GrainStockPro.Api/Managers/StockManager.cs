using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

public sealed class StockManager : IStockManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;

    public StockManager(IDbHelper dbHelper, ICurrentTenantService tenant)
    {
        _dbHelper = dbHelper;
        _tenant = tenant;
    }

    public Task<IReadOnlyList<StockSummaryItemDto>> GetStockSummaryAsync(
        StockSummaryFilterDto filter, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var groupBy = (filter.GroupBy ?? "lot").Trim().ToLowerInvariant();

        var sql = groupBy switch
        {
            "trader" => """
                SELECT
                    t.trader_code AS group_key,
                    t.business_name AS group_name,
                    t.trader_type AS secondary_info,
                    t.city AS location_info,
                    COUNT(l.lot_id)::INT AS lot_count,
                    COALESCE(SUM(l.available_bags), 0)::INT AS total_bags,
                    COALESCE(SUM(l.available_weight), 0.000) AS available_weight,
                    ROUND(COALESCE(SUM(l.available_weight * (u.base_factor_kg / 100.0)), 0), 3) AS quantity_quintals,
                    NULL::NUMERIC(18,3) AS capacity_quintals,
                    NULL::NUMERIC(6,2) AS utilization_pct,
                    CASE WHEN t.is_active THEN 'ACTIVE' ELSE 'INACTIVE' END AS status
                FROM trader_master t
                LEFT JOIN lot_master l
                    ON l.organization_id = t.organization_id
                   AND l.trader_id = t.trader_id
                   AND l.is_cancelled = FALSE
                   AND l.available_weight > 0
                   AND (@WarehouseId::BIGINT IS NULL OR l.warehouse_id = @WarehouseId)
                   AND (@GrainId::BIGINT IS NULL OR l.grain_id = @GrainId)
                LEFT JOIN unit_master u
                    ON u.organization_id = l.organization_id AND u.unit_id = l.unit_id
                WHERE t.organization_id = @OrgId
                  AND (@TraderId::BIGINT IS NULL OR t.trader_id = @TraderId)
                GROUP BY t.trader_id, t.trader_code, t.business_name, t.trader_type, t.city, t.is_active
                ORDER BY quantity_quintals DESC, t.business_name ASC;
                """,

            "warehouse" => """
                SELECT
                    w.warehouse_code AS group_key,
                    w.warehouse_name AS group_name,
                    w.city AS secondary_info,
                    w.state AS location_info,
                    COALESCE((SELECT COUNT(*)::INT FROM lot_master l
                              WHERE l.organization_id = w.organization_id AND l.warehouse_id = w.warehouse_id
                                AND l.is_cancelled = FALSE AND l.available_weight > 0), 0) AS lot_count,
                    COALESCE(SUM(s.current_bags), 0)::INT AS total_bags,
                    COALESCE(SUM(s.current_weight), 0.000) AS available_weight,
                    ROUND(COALESCE(SUM(s.current_weight * (su.base_factor_kg / 100.0)), 0), 3) AS quantity_quintals,
                    ROUND(COALESCE(w.total_capacity * (wu.base_factor_kg / 100.0), 0), 3) AS capacity_quintals,
                    CASE WHEN w.total_capacity > 0
                         THEN ROUND((COALESCE(SUM(s.current_weight * (su.base_factor_kg / 100.0)), 0) /
                                     (w.total_capacity * (wu.base_factor_kg / 100.0))) * 100.0, 2)
                         ELSE 0.00 END AS utilization_pct,
                    CASE WHEN w.is_active THEN 'ACTIVE' ELSE 'INACTIVE' END AS status
                FROM warehouse_master w
                INNER JOIN unit_master wu ON wu.organization_id = w.organization_id AND wu.unit_id = w.capacity_unit_id
                LEFT JOIN stack_master s ON s.organization_id = w.organization_id AND s.warehouse_id = w.warehouse_id AND s.is_active = TRUE
                LEFT JOIN unit_master su ON su.organization_id = s.organization_id AND su.unit_id = s.capacity_unit_id
                WHERE w.organization_id = @OrgId
                  AND (@WarehouseId::BIGINT IS NULL OR w.warehouse_id = @WarehouseId)
                GROUP BY w.warehouse_id, w.warehouse_code, w.warehouse_name, w.city, w.state, w.total_capacity, wu.base_factor_kg, w.is_active
                ORDER BY w.warehouse_name ASC;
                """,

            "godown" => """
                SELECT
                    g.godown_code AS group_key,
                    g.godown_name AS group_name,
                    g.godown_type AS secondary_info,
                    w.warehouse_name AS location_info,
                    COALESCE((SELECT COUNT(DISTINCT la.lot_id)::INT FROM lot_allocation la
                              WHERE la.organization_id = g.organization_id AND la.godown_id = g.godown_id
                                AND la.is_cancelled = FALSE AND la.available_weight > 0), 0) AS lot_count,
                    COALESCE(SUM(s.current_bags), 0)::INT AS total_bags,
                    g.occupied_capacity AS available_weight,
                    ROUND(g.occupied_capacity * (gu.base_factor_kg / 100.0), 3) AS quantity_quintals,
                    ROUND(g.total_capacity * (gu.base_factor_kg / 100.0), 3) AS capacity_quintals,
                    CASE WHEN g.total_capacity > 0
                         THEN ROUND((g.occupied_capacity / g.total_capacity) * 100.0, 2)
                         ELSE 0.00 END AS utilization_pct,
                    CASE WHEN g.is_active THEN 'ACTIVE' ELSE 'INACTIVE' END AS status
                FROM godown_master g
                INNER JOIN warehouse_master w ON w.organization_id = g.organization_id AND w.warehouse_id = g.warehouse_id
                INNER JOIN unit_master gu ON gu.organization_id = g.organization_id AND gu.unit_id = g.capacity_unit_id
                LEFT JOIN stack_master s ON s.organization_id = g.organization_id AND s.godown_id = g.godown_id AND s.is_active = TRUE
                WHERE g.organization_id = @OrgId
                  AND (@WarehouseId::BIGINT IS NULL OR g.warehouse_id = @WarehouseId)
                  AND (@GodownId::BIGINT IS NULL OR g.godown_id = @GodownId)
                GROUP BY g.godown_id, g.godown_code, g.godown_name, g.godown_type, w.warehouse_name, g.occupied_capacity, g.total_capacity, gu.base_factor_kg, g.is_active
                ORDER BY w.warehouse_name ASC, g.godown_name ASC;
                """,

            "stack" => """
                SELECT
                    s.stack_code AS group_key,
                    s.stack_name AS group_name,
                    g.godown_name AS secondary_info,
                    w.warehouse_name AS location_info,
                    COALESCE((SELECT COUNT(DISTINCT la.lot_id)::INT FROM lot_allocation la
                              WHERE la.organization_id = s.organization_id AND la.stack_id = s.stack_id
                                AND la.is_cancelled = FALSE AND la.available_weight > 0), 0) AS lot_count,
                    s.current_bags AS total_bags,
                    s.current_weight AS available_weight,
                    ROUND(s.current_weight * (su.base_factor_kg / 100.0), 3) AS quantity_quintals,
                    ROUND(s.max_weight * (su.base_factor_kg / 100.0), 3) AS capacity_quintals,
                    CASE WHEN s.max_weight > 0
                         THEN ROUND((s.current_weight / s.max_weight) * 100.0, 2)
                         ELSE 0.00 END AS utilization_pct,
                    s.stack_status AS status
                FROM stack_master s
                INNER JOIN godown_master g ON g.organization_id = s.organization_id AND g.godown_id = s.godown_id
                INNER JOIN warehouse_master w ON w.organization_id = s.organization_id AND w.warehouse_id = s.warehouse_id
                INNER JOIN unit_master su ON su.organization_id = s.organization_id AND su.unit_id = s.capacity_unit_id
                WHERE s.organization_id = @OrgId
                  AND (@WarehouseId::BIGINT IS NULL OR s.warehouse_id = @WarehouseId)
                  AND (@GodownId::BIGINT IS NULL OR s.godown_id = @GodownId)
                ORDER BY w.warehouse_name ASC, g.godown_name ASC, s.stack_code ASC;
                """,

            _ => """
                SELECT
                    l.lot_no AS group_key,
                    t.business_name AS group_name,
                    g.grain_name || ' (' || l.grade_code || ')' AS secondary_info,
                    w.warehouse_name AS location_info,
                    1 AS lot_count,
                    l.available_bags AS total_bags,
                    l.available_weight,
                    ROUND(l.available_weight * (u.base_factor_kg / 100.0), 3) AS quantity_quintals,
                    ROUND(l.initial_weight * (u.base_factor_kg / 100.0), 3) AS capacity_quintals,
                    CASE WHEN l.initial_weight > 0
                         THEN ROUND((l.available_weight / l.initial_weight) * 100.0, 2)
                         ELSE 0.00 END AS utilization_pct,
                    l.lot_status AS status
                FROM lot_master l
                INNER JOIN trader_master t ON t.organization_id = l.organization_id AND t.trader_id = l.trader_id
                INNER JOIN grain_master g ON g.organization_id = l.organization_id AND g.grain_id = l.grain_id
                INNER JOIN warehouse_master w ON w.organization_id = l.organization_id AND w.warehouse_id = l.warehouse_id
                INNER JOIN unit_master u ON u.organization_id = l.organization_id AND u.unit_id = l.unit_id
                WHERE l.organization_id = @OrgId
                  AND l.is_cancelled = FALSE
                  AND (@TraderId::BIGINT IS NULL OR l.trader_id = @TraderId)
                  AND (@WarehouseId::BIGINT IS NULL OR l.warehouse_id = @WarehouseId)
                  AND (@GrainId::BIGINT IS NULL OR l.grain_id = @GrainId)
                ORDER BY l.deposit_date DESC, l.lot_no DESC;
                """
        };

        return _dbHelper.QueryAsync<StockSummaryItemDto>(
            sql,
            new
            {
                OrgId = orgId,
                filter.TraderId,
                filter.WarehouseId,
                filter.GodownId,
                filter.GrainId
            },
            cancellationToken: ct);
    }

    public async Task<PagedResult<StockLedgerEntryDto>> GetLedgerAsync(
        StockLedgerFilterDto filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var orgId = _tenant.OrganizationId;
        var sourceType = string.IsNullOrWhiteSpace(filter.SourceType) ? null : filter.SourceType.Trim().ToUpperInvariant();
        var movementType = string.IsNullOrWhiteSpace(filter.MovementType) ? null : filter.MovementType.Trim().ToUpperInvariant();

        const string whereSql = """
            WHERE sl.organization_id = @OrgId
              AND (@TraderId::BIGINT IS NULL OR sl.trader_id = @TraderId)
              AND (@LotId::BIGINT IS NULL OR sl.lot_id = @LotId)
              AND (@WarehouseId::BIGINT IS NULL OR sl.warehouse_id = @WarehouseId)
              AND (@GodownId::BIGINT IS NULL OR sl.godown_id = @GodownId)
              AND (@StackId::BIGINT IS NULL OR sl.stack_id = @StackId)
              AND (@SourceType::TEXT IS NULL OR sl.source_type = @SourceType)
              AND (@MovementType::TEXT IS NULL OR sl.movement_type = @MovementType)
              AND (@FromDate::DATE IS NULL OR sl.movement_date::DATE >= @FromDate)
              AND (@ToDate::DATE IS NULL OR sl.movement_date::DATE <= @ToDate)
            """;

        var countSql = $"SELECT COUNT(*)::INT FROM stock_ledger sl {whereSql};";
        var listSql = $"""
            SELECT
                sl.stock_ledger_id, sl.entry_no, sl.movement_date,
                w.warehouse_name, g.godown_name, s.stack_code,
                t.business_name AS trader_name, gr.grain_name, l.lot_no, u.unit_code,
                sl.source_type, sl.source_id, sl.movement_type,
                sl.bags_in, sl.bags_out, sl.weight_in, sl.weight_out,
                sl.balance_bags, sl.balance_weight, sl.remarks,
                usr.full_name AS created_by_name
            FROM stock_ledger sl
            INNER JOIN warehouse_master w ON w.organization_id = sl.organization_id AND w.warehouse_id = sl.warehouse_id
            INNER JOIN godown_master g ON g.organization_id = sl.organization_id AND g.godown_id = sl.godown_id
            INNER JOIN stack_master s ON s.organization_id = sl.organization_id AND s.stack_id = sl.stack_id
            INNER JOIN trader_master t ON t.organization_id = sl.organization_id AND t.trader_id = sl.trader_id
            INNER JOIN grain_master gr ON gr.organization_id = sl.organization_id AND gr.grain_id = sl.grain_id
            INNER JOIN lot_master l ON l.organization_id = sl.organization_id AND l.lot_id = sl.lot_id
            INNER JOIN unit_master u ON u.organization_id = sl.organization_id AND u.unit_id = sl.unit_id
            LEFT JOIN user_master usr ON usr.user_id = sl.created_by
            {whereSql}
            ORDER BY sl.movement_date DESC, sl.stock_ledger_id DESC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new
        {
            OrgId = orgId,
            filter.TraderId,
            filter.LotId,
            filter.WarehouseId,
            filter.GodownId,
            filter.StackId,
            SourceType = sourceType,
            MovementType = movementType,
            filter.FromDate,
            filter.ToDate,
            PageSize = pageSize,
            Offset = offset
        };

        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<StockLedgerEntryDto>(listSql, param, cancellationToken: ct);
        return PagedResult<StockLedgerEntryDto>.Create(items, total, page, pageSize);
    }
}
