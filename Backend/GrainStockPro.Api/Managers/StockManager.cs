using System.Data;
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

            "lot" => """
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
                """,

            _ => throw new AppException($"Invalid groupBy value '{filter.GroupBy}'. Allowed: trader, lot, warehouse, godown, stack.")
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
              AND (@FromDate::DATE IS NULL OR (sl.movement_date AT TIME ZONE 'Asia/Kolkata')::DATE >= @FromDate)
              AND (@ToDate::DATE IS NULL OR (sl.movement_date AT TIME ZONE 'Asia/Kolkata')::DATE <= @ToDate)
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
            LEFT JOIN user_master usr ON usr.organization_id = sl.organization_id AND usr.user_id = sl.created_by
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

    public async Task<PagedResult<StackTransferDto>> GetTransfersAsync(int page = 1, int pageSize = 15, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var orgId = _tenant.OrganizationId;

        var total = await _dbHelper.ExecuteScalarAsync<int>(
            "SELECT COUNT(*)::INT FROM stack_transfer WHERE organization_id = @OrgId;",
            new { OrgId = orgId }, cancellationToken: ct);

        const string sql = """
            SELECT
                st.transfer_id, st.transfer_no, st.transfer_date,
                w.warehouse_name, t.business_name AS trader_name, gr.grain_name, l.lot_no,
                fg.godown_name AS from_godown_name, fs.stack_code AS from_stack_code,
                tg.godown_name AS to_godown_name, ts.stack_code AS to_stack_code,
                st.transfer_bags, st.transfer_weight, u.unit_code,
                st.reason, st.transfer_status,
                usr.full_name AS created_by_name, st.created_on
            FROM stack_transfer st
            JOIN warehouse_master w ON w.organization_id = st.organization_id AND w.warehouse_id = st.warehouse_id
            JOIN trader_master t ON t.organization_id = st.organization_id AND t.trader_id = st.trader_id
            JOIN grain_master gr ON gr.organization_id = st.organization_id AND gr.grain_id = st.grain_id
            JOIN lot_master l ON l.organization_id = st.organization_id AND l.lot_id = st.lot_id
            JOIN godown_master fg ON fg.organization_id = st.organization_id AND fg.godown_id = st.from_godown_id
            JOIN stack_master fs ON fs.organization_id = st.organization_id AND fs.stack_id = st.from_stack_id
            JOIN godown_master tg ON tg.organization_id = st.organization_id AND tg.godown_id = st.to_godown_id
            JOIN stack_master ts ON ts.organization_id = st.organization_id AND ts.stack_id = st.to_stack_id
            JOIN unit_master u ON u.organization_id = st.organization_id AND u.unit_id = st.unit_id
            LEFT JOIN user_master usr ON usr.organization_id = st.organization_id AND usr.user_id = st.created_by
            WHERE st.organization_id = @OrgId
            ORDER BY st.transfer_date DESC, st.transfer_id DESC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var items = await _dbHelper.QueryAsync<StackTransferDto>(
            sql, new { OrgId = orgId, PageSize = pageSize, Offset = offset }, cancellationToken: ct);

        return PagedResult<StackTransferDto>.Create(items, total, page, pageSize);
    }

    public async Task<StackTransferDto> TransferStackAsync(CreateStackTransferRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        var transferId = await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var srcAlloc = await _dbHelper.QueryFirstOrDefaultAsync<TransferAllocRow>("""
                SELECT la.allocation_id, la.lot_id, la.warehouse_id, la.godown_id, la.stack_id, la.unit_id,
                       la.available_bags, la.available_weight, la.is_cancelled,
                       l.trader_id, l.grain_id, l.lot_no, l.lot_status, l.is_cancelled AS lot_cancelled,
                       u.base_factor_kg AS unit_factor_kg
                FROM lot_allocation la
                JOIN lot_master l ON l.organization_id = la.organization_id AND l.lot_id = la.lot_id
                JOIN unit_master u ON u.organization_id = la.organization_id AND u.unit_id = la.unit_id
                WHERE la.organization_id = @OrgId AND la.allocation_id = @AllocId
                FOR UPDATE OF la, l;
                """, new { OrgId = orgId, AllocId = request.FromAllocationId }, tx, cancellationToken: ct)
                ?? throw new NotFoundException("Source stack allocation not found in your organization.");

            if (srcAlloc.IsCancelled || srcAlloc.LotCancelled)
                throw new AppException("Cannot transfer stock from a cancelled lot or allocation.");
            if (srcAlloc.StackId == request.ToStackId)
                throw new AppException("Destination stack must be different from the source stack.");
            if (request.TransferWeight > srcAlloc.AvailableWeight)
                throw new AppException($"Transfer weight ({request.TransferWeight:0.000}) exceeds available allocation weight ({srcAlloc.AvailableWeight:0.000}).");
            if (request.TransferBags > srcAlloc.AvailableBags)
                throw new AppException($"Transfer bags ({request.TransferBags}) exceed available allocation bags ({srcAlloc.AvailableBags}).");

            var godownIds = new[] { srcAlloc.GodownId, request.ToGodownId }.Distinct().OrderBy(id => id).ToArray();
            var godownMap = new Dictionary<long, TransferGodownRow>();
            foreach (var gId in godownIds)
            {
                var g = await _dbHelper.QueryFirstOrDefaultAsync<TransferGodownRow>("""
                    SELECT g.godown_id, g.warehouse_id, g.godown_code, g.total_capacity, g.occupied_capacity, g.is_active,
                           u.base_factor_kg AS capacity_factor_kg
                    FROM godown_master g
                    JOIN unit_master u ON u.organization_id = g.organization_id AND u.unit_id = g.capacity_unit_id
                    WHERE g.organization_id = @OrgId AND g.godown_id = @GodownId
                    FOR UPDATE OF g;
                    """, new { OrgId = orgId, GodownId = gId }, tx, cancellationToken: ct)
                    ?? throw new NotFoundException($"Godown {gId} not found in your organization.");
                godownMap[gId] = g;
            }

            var toGodown = godownMap[request.ToGodownId];
            if (toGodown.WarehouseId != srcAlloc.WarehouseId || !toGodown.IsActive)
                throw new AppException("Destination godown must be active and in the same warehouse.");

            var stackIds = new[] { srcAlloc.StackId, request.ToStackId }.OrderBy(id => id).ToArray();
            var stackMap = new Dictionary<long, TransferStackRow>();
            foreach (var sId in stackIds)
            {
                var s = await _dbHelper.QueryFirstOrDefaultAsync<TransferStackRow>("""
                    SELECT s.stack_id, s.warehouse_id, s.godown_id, s.stack_code,
                           s.max_bags, s.current_bags, s.max_weight, s.current_weight,
                           s.stack_status, s.is_active, u.base_factor_kg AS capacity_factor_kg
                    FROM stack_master s
                    JOIN unit_master u ON u.organization_id = s.organization_id AND u.unit_id = s.capacity_unit_id
                    WHERE s.organization_id = @OrgId AND s.stack_id = @StackId
                    FOR UPDATE OF s;
                    """, new { OrgId = orgId, StackId = sId }, tx, cancellationToken: ct)
                    ?? throw new NotFoundException($"Stack {sId} not found in your organization.");
                stackMap[sId] = s;
            }

            var fromStack = stackMap[srcAlloc.StackId];
            var toStack = stackMap[request.ToStackId];
            if (toStack.WarehouseId != srcAlloc.WarehouseId || toStack.GodownId != request.ToGodownId || !toStack.IsActive)
                throw new AppException("Destination stack must be active and belong to the selected godown and warehouse.");
            if (toStack.StackStatus is "BLOCKED" or "FUMIGATION" or "MAINTENANCE")
                throw new AppException($"Destination stack '{toStack.StackCode}' is currently {toStack.StackStatus}.");

            var weightInFromStackUnit = UnitConversionHelper.ConvertWeight(request.TransferWeight, srcAlloc.UnitFactorKg, fromStack.CapacityFactorKg);
            var weightInToStackUnit = UnitConversionHelper.ConvertWeight(request.TransferWeight, srcAlloc.UnitFactorKg, toStack.CapacityFactorKg);
            var weightInFromGodownUnit = UnitConversionHelper.ConvertWeight(request.TransferWeight, srcAlloc.UnitFactorKg, godownMap[srcAlloc.GodownId].CapacityFactorKg);
            var weightInToGodownUnit = UnitConversionHelper.ConvertWeight(request.TransferWeight, srcAlloc.UnitFactorKg, toGodown.CapacityFactorKg);

            if (toStack.CurrentWeight + weightInToStackUnit > toStack.MaxWeight)
                throw new AppException($"Destination stack '{toStack.StackCode}' weight capacity exceeded.");
            if (toStack.MaxBags > 0 && toStack.CurrentBags + request.TransferBags > toStack.MaxBags)
                throw new AppException($"Destination stack '{toStack.StackCode}' bag capacity exceeded.");
            if (request.ToGodownId != srcAlloc.GodownId && toGodown.OccupiedCapacity + weightInToGodownUnit > toGodown.TotalCapacity)
                throw new AppException($"Destination godown '{toGodown.GodownCode}' capacity exceeded.");

            // 1. Reduce source allocation (stock stays in warehouse!)
            var newSrcBags = srcAlloc.AvailableBags - request.TransferBags;
            var newSrcWeight = Math.Round(srcAlloc.AvailableWeight - request.TransferWeight, 3);
            await _dbHelper.ExecuteAsync("""
                UPDATE lot_allocation
                SET allocated_bags = allocated_bags - @Bags,
                    allocated_weight = allocated_weight - @Weight,
                    available_bags = @NewBags,
                    available_weight = @NewWeight,
                    allocation_status = CASE WHEN @NewWeight = 0 AND @NewBags = 0 THEN 'RELEASED' ELSE allocation_status END,
                    modified_by = @UserId
                WHERE organization_id = @OrgId AND allocation_id = @AllocId;
                """, new { Bags = request.TransferBags, Weight = request.TransferWeight, NewBags = newSrcBags, NewWeight = newSrcWeight, UserId = userId, OrgId = orgId, AllocId = srcAlloc.AllocationId }, tx, cancellationToken: ct);

            // 2. Create destination allocation row for same lot
            var nextSeq = await _dbHelper.ExecuteScalarAsync<int>(
                "SELECT COALESCE(MAX(allocation_seq), 0)::INT + 1 FROM lot_allocation WHERE organization_id = @OrgId AND lot_id = @LotId;",
                new { OrgId = orgId, srcAlloc.LotId }, tx, cancellationToken: ct);

            var toAllocId = await _dbHelper.ExecuteScalarAsync<long>("""
                INSERT INTO lot_allocation (
                    organization_id, lot_id, warehouse_id, godown_id, stack_id, allocation_seq, unit_id,
                    allocated_bags, allocated_weight, released_bags, released_weight,
                    available_bags, available_weight, allocation_date, allocation_status,
                    approval_status, approved_by, approved_on, created_by
                )
                VALUES (
                    @OrgId, @LotId, @WarehouseId, @GodownId, @StackId, @Seq, @UnitId,
                    @Bags, @Weight, 0, 0.000, @Bags, @Weight, @Date, 'ACTIVE',
                    'APPROVED', @UserId, NOW(), @UserId
                )
                RETURNING allocation_id;
                """, new
            {
                OrgId = orgId, srcAlloc.LotId, srcAlloc.WarehouseId,
                GodownId = request.ToGodownId, StackId = request.ToStackId,
                Seq = nextSeq, srcAlloc.UnitId,
                Bags = request.TransferBags, Weight = request.TransferWeight,
                Date = request.TransferDate, UserId = userId
            }, tx, cancellationToken: ct);

            // 3. Update source & destination stacks
            var fromStackNewBags = Math.Max(0, fromStack.CurrentBags - request.TransferBags);
            var fromStackNewWeight = Math.Max(0m, Math.Round(fromStack.CurrentWeight - weightInFromStackUnit, 3));
            var toStackNewBags = toStack.CurrentBags + request.TransferBags;
            var toStackNewWeight = Math.Round(toStack.CurrentWeight + weightInToStackUnit, 3);

            await _dbHelper.ExecuteAsync(
                "UPDATE stack_master SET current_bags = @Bags, current_weight = @Weight, stack_status = @Status, modified_by = @UserId WHERE organization_id = @OrgId AND stack_id = @StackId;",
                new { Bags = fromStackNewBags, Weight = fromStackNewWeight, Status = OutwardValidationRules.ComputeStackStatusAfterChange(fromStack.MaxWeight, fromStack.MaxBags, fromStackNewWeight, fromStackNewBags), UserId = userId, OrgId = orgId, StackId = fromStack.StackId }, tx, cancellationToken: ct);

            await _dbHelper.ExecuteAsync(
                "UPDATE stack_master SET current_bags = @Bags, current_weight = @Weight, stack_status = @Status, modified_by = @UserId WHERE organization_id = @OrgId AND stack_id = @StackId;",
                new { Bags = toStackNewBags, Weight = toStackNewWeight, Status = OutwardValidationRules.ComputeStackStatusAfterChange(toStack.MaxWeight, toStack.MaxBags, toStackNewWeight, toStackNewBags), UserId = userId, OrgId = orgId, StackId = toStack.StackId }, tx, cancellationToken: ct);

            // 4. Update godowns only when transferring across different godowns
            if (request.ToGodownId != srcAlloc.GodownId)
            {
                await _dbHelper.ExecuteAsync(
                    "UPDATE godown_master SET occupied_capacity = GREATEST(occupied_capacity - @W, 0.000), modified_by = @UserId WHERE organization_id = @OrgId AND godown_id = @GId;",
                    new { W = weightInFromGodownUnit, UserId = userId, OrgId = orgId, GId = srcAlloc.GodownId }, tx, cancellationToken: ct);
                await _dbHelper.ExecuteAsync(
                    "UPDATE godown_master SET occupied_capacity = occupied_capacity + @W, modified_by = @UserId WHERE organization_id = @OrgId AND godown_id = @GId;",
                    new { W = weightInToGodownUnit, UserId = userId, OrgId = orgId, GId = request.ToGodownId }, tx, cancellationToken: ct);
            }

            // 5. Insert Stack_Transfer header
            var trfNo = await GenerateSeqAsync(orgId, "TRF", request.TransferDate.Year, "stack_transfer", "transfer_no", 90000L, tx, ct);
            var id = await _dbHelper.ExecuteScalarAsync<long>("""
                INSERT INTO stack_transfer (
                    organization_id, transfer_no, transfer_date, warehouse_id, trader_id, grain_id, lot_id, unit_id,
                    from_allocation_id, from_godown_id, from_stack_id,
                    to_allocation_id, to_godown_id, to_stack_id,
                    transfer_bags, transfer_weight, reason, transfer_status, created_by
                )
                VALUES (
                    @OrgId, @TrfNo, @Date, @WhId, @TrId, @GrId, @LotId, @UnitId,
                    @FromAlloc, @FromGd, @FromSt, @ToAlloc, @ToGd, @ToSt,
                    @Bags, @Weight, @Reason, 'COMPLETED', @UserId
                )
                RETURNING transfer_id;
                """, new
            {
                OrgId = orgId, TrfNo = trfNo, Date = request.TransferDate, WhId = srcAlloc.WarehouseId,
                TrId = srcAlloc.TraderId, GrId = srcAlloc.GrainId, srcAlloc.LotId, srcAlloc.UnitId,
                FromAlloc = srcAlloc.AllocationId, FromGd = srcAlloc.GodownId, FromSt = srcAlloc.StackId,
                ToAlloc = toAllocId, ToGd = request.ToGodownId, ToSt = request.ToStackId,
                Bags = request.TransferBags, Weight = request.TransferWeight,
                Reason = request.Reason.Trim(), UserId = userId
            }, tx, cancellationToken: ct);

            // 6. Paired immutable Stock_Ledger entries (TRANSFER_OUT + TRANSFER_IN — net warehouse stock = 0)
            var outEntryNo = await GenerateSeqAsync(orgId, "STL", request.TransferDate.Year, "stock_ledger", "entry_no", 40000L, tx, ct);
            var fromBalLotUnit = UnitConversionHelper.ConvertWeight(fromStackNewWeight, fromStack.CapacityFactorKg, srcAlloc.UnitFactorKg);
            await _dbHelper.ExecuteAsync("""
                INSERT INTO stock_ledger (
                    organization_id, entry_no, movement_date,
                    warehouse_id, godown_id, stack_id, trader_id, grain_id, lot_id, unit_id,
                    source_type, source_id, source_detail_id, movement_type,
                    bags_in, bags_out, weight_in, weight_out, balance_bags, balance_weight, remarks, created_by
                )
                VALUES (
                    @OrgId, @EntryNo, NOW(),
                    @WhId, @GdId, @StId, @TrId, @GrId, @LotId, @UnitId,
                    'TRANSFER_OUT', @SrcId, @DetailId, 'OUT',
                    0, @Bags, 0.000, @Weight, @BalBags, @BalWeight, @Remarks, @UserId
                );
                """, new
            {
                OrgId = orgId, EntryNo = outEntryNo, WhId = srcAlloc.WarehouseId, GdId = srcAlloc.GodownId, StId = srcAlloc.StackId,
                TrId = srcAlloc.TraderId, GrId = srcAlloc.GrainId, srcAlloc.LotId, srcAlloc.UnitId,
                SrcId = id, DetailId = srcAlloc.AllocationId, Bags = request.TransferBags, Weight = request.TransferWeight,
                BalBags = fromStackNewBags, BalWeight = fromBalLotUnit,
                Remarks = $"Stack transfer {trfNo} OUT to {toStack.StackCode}: {request.Reason.Trim()}", UserId = userId
            }, tx, cancellationToken: ct);

            var inEntryNo = await GenerateSeqAsync(orgId, "STL", request.TransferDate.Year, "stock_ledger", "entry_no", 40000L, tx, ct);
            var toBalLotUnit = UnitConversionHelper.ConvertWeight(toStackNewWeight, toStack.CapacityFactorKg, srcAlloc.UnitFactorKg);
            await _dbHelper.ExecuteAsync("""
                INSERT INTO stock_ledger (
                    organization_id, entry_no, movement_date,
                    warehouse_id, godown_id, stack_id, trader_id, grain_id, lot_id, unit_id,
                    source_type, source_id, source_detail_id, movement_type,
                    bags_in, bags_out, weight_in, weight_out, balance_bags, balance_weight, remarks, created_by
                )
                VALUES (
                    @OrgId, @EntryNo, NOW(),
                    @WhId, @GdId, @StId, @TrId, @GrId, @LotId, @UnitId,
                    'TRANSFER_IN', @SrcId, @DetailId, 'IN',
                    @Bags, 0, @Weight, 0.000, @BalBags, @BalWeight, @Remarks, @UserId
                );
                """, new
            {
                OrgId = orgId, EntryNo = inEntryNo, WhId = srcAlloc.WarehouseId, GdId = request.ToGodownId, StId = request.ToStackId,
                TrId = srcAlloc.TraderId, GrId = srcAlloc.GrainId, srcAlloc.LotId, srcAlloc.UnitId,
                SrcId = id, DetailId = toAllocId, Bags = request.TransferBags, Weight = request.TransferWeight,
                BalBags = toStackNewBags, BalWeight = toBalLotUnit,
                Remarks = $"Stack transfer {trfNo} IN from {fromStack.StackCode}: {request.Reason.Trim()}", UserId = userId
            }, tx, cancellationToken: ct);

            return id;
        }, IsolationLevel.ReadCommitted, ct);

        var paged = await GetTransfersAsync(1, 10, ct);
        return paged.Items.First(x => x.TransferId == transferId);
    }

    private async Task<string> GenerateSeqAsync(
        long orgId, string codePrefix, int year, string table, string column, long offset, IDbTransaction tx, CancellationToken ct)
    {
        await _dbHelper.ExecuteAsync(
            "SELECT pg_advisory_xact_lock(@LockKey);",
            new { LockKey = (orgId * 100000L) + offset + year }, tx, cancellationToken: ct);
        var prefix = $"{codePrefix}-{year}-";
        var next = await _dbHelper.ExecuteScalarAsync<int>($"""
            SELECT COALESCE(MAX(CAST(SPLIT_PART({column}, '-', 3) AS INT)), 0) + 1
            FROM {table}
            WHERE organization_id = @OrgId AND {column} LIKE @Prefix AND SPLIT_PART({column}, '-', 3) ~ '^[0-9]+$';
            """, new { OrgId = orgId, Prefix = $"{prefix}%" }, tx, cancellationToken: ct);
        return $"{prefix}{next:D6}";
    }

    private sealed class TransferAllocRow
    {
        public long AllocationId { get; init; }
        public long LotId { get; init; }
        public long WarehouseId { get; init; }
        public long GodownId { get; init; }
        public long StackId { get; init; }
        public long UnitId { get; init; }
        public int AvailableBags { get; init; }
        public decimal AvailableWeight { get; init; }
        public bool IsCancelled { get; init; }
        public long TraderId { get; init; }
        public long GrainId { get; init; }
        public string LotNo { get; init; } = string.Empty;
        public string LotStatus { get; init; } = string.Empty;
        public bool LotCancelled { get; init; }
        public decimal UnitFactorKg { get; init; } = 100m;
    }

    private sealed class TransferGodownRow
    {
        public long GodownId { get; init; }
        public long WarehouseId { get; init; }
        public string GodownCode { get; init; } = string.Empty;
        public decimal TotalCapacity { get; init; }
        public decimal OccupiedCapacity { get; init; }
        public bool IsActive { get; init; }
        public decimal CapacityFactorKg { get; init; } = 100m;
    }

    private sealed class TransferStackRow
    {
        public long StackId { get; init; }
        public long WarehouseId { get; init; }
        public long GodownId { get; init; }
        public string StackCode { get; init; } = string.Empty;
        public int MaxBags { get; init; }
        public int CurrentBags { get; init; }
        public decimal MaxWeight { get; init; }
        public decimal CurrentWeight { get; init; }
        public string StackStatus { get; init; } = string.Empty;
        public bool IsActive { get; init; }
        public decimal CapacityFactorKg { get; init; } = 100m;
    }
}
