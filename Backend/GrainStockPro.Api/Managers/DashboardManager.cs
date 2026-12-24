using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

/// <summary>
/// Real-time executive dashboard metrics queried directly from PostgreSQL
/// with strict Organization_Id multi-tenant isolation.
/// All grain weights are normalized to Quintals (1 Quintal = 100 KG).
/// </summary>
public sealed class DashboardManager : IDashboardManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _currentTenant;

    public DashboardManager(IDbHelper dbHelper, ICurrentTenantService currentTenant)
    {
        _dbHelper = dbHelper;
        _currentTenant = currentTenant;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var orgId = _currentTenant.OrganizationId;

        const string sql = """
            SELECT
                (SELECT COUNT(*)::INT
                 FROM trader_master
                 WHERE organization_id = @OrganizationId AND is_active = TRUE) AS total_traders,

                (SELECT COUNT(*)::INT
                 FROM warehouse_master
                 WHERE organization_id = @OrganizationId AND is_active = TRUE) AS total_warehouses,

                COALESCE((
                    SELECT ROUND(SUM(l.available_weight * (um.base_factor_kg / 100.0)), 3)
                    FROM lot_master l
                    INNER JOIN unit_master um
                        ON um.organization_id = l.organization_id AND um.unit_id = l.unit_id
                    WHERE l.organization_id = @OrganizationId
                      AND l.is_cancelled = FALSE
                      AND l.lot_status IN ('OPEN', 'ALLOCATED', 'PARTIAL_RELEASE', 'ON_HOLD')
                ), 0.000) AS total_grain_stock_quintals,

                COALESCE((
                    SELECT ROUND(SUM(i.actual_net_weight * (um.base_factor_kg / 100.0)), 3)
                    FROM inward_transaction i
                    INNER JOIN unit_master um
                        ON um.organization_id = i.organization_id AND um.unit_id = i.unit_id
                    WHERE i.organization_id = @OrganizationId
                      AND i.inward_date = (NOW() AT TIME ZONE 'Asia/Kolkata')::DATE
                      AND i.is_cancelled = FALSE
                ), 0.000) AS todays_inward_quintals,

                COALESCE((
                    SELECT ROUND(SUM(o.total_net_weight * (um.base_factor_kg / 100.0)), 3)
                    FROM outward_transaction o
                    INNER JOIN unit_master um
                        ON um.organization_id = o.organization_id AND um.unit_id = o.unit_id
                    WHERE o.organization_id = @OrganizationId
                      AND o.outward_date = (NOW() AT TIME ZONE 'Asia/Kolkata')::DATE
                      AND o.is_cancelled = FALSE
                ), 0.000) AS todays_outward_quintals,

                (SELECT COUNT(*)::INT
                 FROM lot_master
                 WHERE organization_id = @OrganizationId
                   AND is_cancelled = FALSE
                   AND lot_status IN ('OPEN', 'ALLOCATED', 'PARTIAL_RELEASE')) AS active_lots,

                (SELECT COUNT(*)::INT
                 FROM warehouse_receipt
                 WHERE organization_id = @OrganizationId
                   AND is_cancelled = FALSE
                   AND approval_status IN ('DRAFT', 'PENDING')) AS pending_warehouse_receipts,

                COALESCE((
                    SELECT ROUND(SUM(balance_amount), 2)
                    FROM storage_charges
                    WHERE organization_id = @OrganizationId
                      AND is_cancelled = FALSE
                      AND charge_status NOT IN ('WAIVED', 'CANCELLED')
                ), 0.00) AS outstanding_storage_charges;
            """;

        var summary = await _dbHelper.QueryFirstOrDefaultAsync<DashboardSummaryDto>(
            sql,
            new { OrganizationId = orgId },
            cancellationToken: cancellationToken) ?? new DashboardSummaryDto();

        return new DashboardSummaryDto
        {
            TotalTraders = summary.TotalTraders,
            TotalWarehouses = summary.TotalWarehouses,
            TotalGrainStockQuintals = summary.TotalGrainStockQuintals,
            TodaysInwardQuintals = summary.TodaysInwardQuintals,
            TodaysOutwardQuintals = summary.TodaysOutwardQuintals,
            ActiveLots = summary.ActiveLots,
            PendingWarehouseReceipts = summary.PendingWarehouseReceipts,
            OutstandingStorageCharges = summary.OutstandingStorageCharges,
            GeneratedAtUtc = DateTimeOffset.UtcNow
        };
    }

    public async Task<DashboardChartsDto> GetChartsAsync(CancellationToken cancellationToken = default)
    {
        var orgId = _currentTenant.OrganizationId;

        const string commoditySql = """
            SELECT
                g.grain_name,
                ROUND(SUM(l.available_weight * (um.base_factor_kg / 100.0)), 3) AS stock_quintals,
                COUNT(l.lot_id)::INT AS lot_count
            FROM lot_master l
            INNER JOIN grain_master g
                ON g.organization_id = l.organization_id AND g.grain_id = l.grain_id
            INNER JOIN unit_master um
                ON um.organization_id = l.organization_id AND um.unit_id = l.unit_id
            WHERE l.organization_id = @OrganizationId
              AND l.is_cancelled = FALSE
              AND l.available_weight > 0
            GROUP BY g.grain_name
            ORDER BY stock_quintals DESC;
            """;

        const string monthlyFlowSql = """
            WITH months AS (
                SELECT generate_series(
                    DATE_TRUNC('month', (NOW() AT TIME ZONE 'Asia/Kolkata')::DATE) - INTERVAL '5 months',
                    DATE_TRUNC('month', (NOW() AT TIME ZONE 'Asia/Kolkata')::DATE),
                    INTERVAL '1 month'
                )::DATE AS month_start
            ),
            inward_agg AS (
                SELECT
                    DATE_TRUNC('month', i.inward_date)::DATE AS month_start,
                    SUM(i.actual_net_weight * (um.base_factor_kg / 100.0)) AS qty_qtl
                FROM inward_transaction i
                INNER JOIN unit_master um
                    ON um.organization_id = i.organization_id AND um.unit_id = i.unit_id
                WHERE i.organization_id = @OrganizationId
                  AND i.is_cancelled = FALSE
                  AND i.inward_date >= (DATE_TRUNC('month', (NOW() AT TIME ZONE 'Asia/Kolkata')::DATE) - INTERVAL '5 months')::DATE
                GROUP BY 1
            ),
            outward_agg AS (
                SELECT
                    DATE_TRUNC('month', o.outward_date)::DATE AS month_start,
                    SUM(o.total_net_weight * (um.base_factor_kg / 100.0)) AS qty_qtl
                FROM outward_transaction o
                INNER JOIN unit_master um
                    ON um.organization_id = o.organization_id AND um.unit_id = o.unit_id
                WHERE o.organization_id = @OrganizationId
                  AND o.is_cancelled = FALSE
                  AND o.outward_date >= (DATE_TRUNC('month', (NOW() AT TIME ZONE 'Asia/Kolkata')::DATE) - INTERVAL '5 months')::DATE
                GROUP BY 1
            )
            SELECT
                TO_CHAR(m.month_start, 'Mon YYYY') AS month_label,
                ROUND(COALESCE(ia.qty_qtl, 0), 3) AS inward_quintals,
                ROUND(COALESCE(oa.qty_qtl, 0), 3) AS outward_quintals
            FROM months m
            LEFT JOIN inward_agg ia ON ia.month_start = m.month_start
            LEFT JOIN outward_agg oa ON oa.month_start = m.month_start
            ORDER BY m.month_start;
            """;

        const string capacitySql = """
            SELECT
                w.warehouse_name,
                ROUND(COALESCE(SUM(g.occupied_capacity * (gu.base_factor_kg / 100.0)), 0), 3) AS occupied_quintals,
                ROUND(COALESCE(SUM(g.total_capacity * (gu.base_factor_kg / 100.0)), 0), 3) AS total_capacity_quintals,
                CASE
                    WHEN COALESCE(SUM(g.total_capacity * (gu.base_factor_kg / 100.0)), 0) > 0
                    THEN ROUND(
                        (SUM(g.occupied_capacity * (gu.base_factor_kg / 100.0)) /
                         SUM(g.total_capacity * (gu.base_factor_kg / 100.0))) * 100.0, 2)
                    ELSE 0.00
                END AS utilization_pct
            FROM warehouse_master w
            LEFT JOIN godown_master g
                ON g.organization_id = w.organization_id
               AND g.warehouse_id = w.warehouse_id
               AND g.is_active = TRUE
            LEFT JOIN unit_master gu
                ON gu.organization_id = g.organization_id
               AND gu.unit_id = g.capacity_unit_id
            WHERE w.organization_id = @OrganizationId
              AND w.is_active = TRUE
            GROUP BY w.warehouse_id, w.warehouse_name
            ORDER BY w.warehouse_name;
            """;

        var stockByCommodity = await _dbHelper.QueryAsync<CommodityStockChartItemDto>(
            commoditySql, new { OrganizationId = orgId }, cancellationToken: cancellationToken);

        var monthlyFlow = await _dbHelper.QueryAsync<MonthlyFlowChartItemDto>(
            monthlyFlowSql, new { OrganizationId = orgId }, cancellationToken: cancellationToken);

        var capacity = await _dbHelper.QueryAsync<WarehouseCapacityChartItemDto>(
            capacitySql, new { OrganizationId = orgId }, cancellationToken: cancellationToken);

        return new DashboardChartsDto
        {
            StockByCommodity = stockByCommodity,
            MonthlyFlow = monthlyFlow,
            WarehouseCapacity = capacity
        };
    }

    public async Task<DashboardOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var summary = await GetSummaryAsync(cancellationToken);
        var charts = await GetChartsAsync(cancellationToken);

        return new DashboardOverviewDto
        {
            Summary = summary,
            Charts = charts
        };
    }
}
