using System.Data;
using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using GrainStockPro.Api.Reports;

namespace GrainStockPro.Api.Managers;

/// <summary>
/// Concurrency-safe Outward Grain Release manager.
/// Uses PostgreSQL transactions + deterministic FOR UPDATE row locking
/// across outward_transaction -> lot_master -> lot_allocation -> godown_master -> stack_master
/// to guarantee stock can never become negative or be deducted twice.
/// </summary>
public sealed class OutwardManager : IOutwardManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;
    private readonly IConfiguration _configuration;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public OutwardManager(
        IDbHelper dbHelper,
        ICurrentTenantService tenant,
        IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor)
    {
        _dbHelper = dbHelper;
        _tenant = tenant;
        _configuration = configuration;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task<PagedResult<OutwardDto>> GetPagedAsync(OutwardFilterDto filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var orgId = _tenant.OrganizationId;
        var searchPattern = string.IsNullOrWhiteSpace(filter.Search) ? null : $"%{filter.Search.Trim()}%";
        var status = string.IsNullOrWhiteSpace(filter.Status) ? null : filter.Status.Trim().ToUpperInvariant();

        const string whereSql = """
            WHERE o.organization_id = @OrgId
              AND (@TraderId::BIGINT IS NULL OR o.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR o.warehouse_id = @WarehouseId)
              AND (@Status::TEXT IS NULL OR o.outward_status = @Status)
              AND (@FromDate::DATE IS NULL OR o.outward_date >= @FromDate)
              AND (@ToDate::DATE IS NULL OR o.outward_date <= @ToDate)
              AND (@SearchPattern::TEXT IS NULL OR
                   o.outward_no ILIKE @SearchPattern OR
                   o.vehicle_no ILIKE @SearchPattern OR
                   t.business_name ILIKE @SearchPattern)
            """;

        var countSql = $"""
            SELECT COUNT(*)::INT
            FROM outward_transaction o
            INNER JOIN trader_master t ON t.organization_id = o.organization_id AND t.trader_id = o.trader_id
            {whereSql};
            """;

        var listSql = $"""
            SELECT
                o.outward_id, o.organization_id, org.organization_name,
                o.outward_no, o.outward_date,
                o.warehouse_id, w.warehouse_name,
                CONCAT_WS(', ', w.address_line1, w.city, w.state, w.pincode) AS warehouse_address,
                o.trader_id, t.business_name AS trader_name, t.mobile_no AS trader_mobile,
                o.receipt_id, wr.receipt_no, o.release_type,
                o.delivery_order_no, o.authorized_person, o.vehicle_no,
                o.driver_name, o.driver_mobile,
                o.total_bags, o.total_gross_weight, o.total_tare_weight, o.total_net_weight,
                u.unit_code, o.remarks, o.outward_status, o.approval_status,
                o.is_cancelled, o.cancellation_reason,
                (SELECT STRING_AGG(DISTINCT l.lot_no, ', ')
                 FROM outward_detail od
                 INNER JOIN lot_master l ON l.organization_id = od.organization_id AND l.lot_id = od.lot_id
                 WHERE od.organization_id = o.organization_id AND od.outward_id = o.outward_id) AS lot_summary,
                (SELECT gp.gate_pass_no FROM gate_pass gp
                 WHERE gp.organization_id = o.organization_id AND gp.outward_id = o.outward_id AND gp.is_cancelled = FALSE
                 LIMIT 1) AS gate_pass_no,
                o.created_on
            FROM outward_transaction o
            INNER JOIN organization_master org ON org.organization_id = o.organization_id
            INNER JOIN warehouse_master w ON w.organization_id = o.organization_id AND w.warehouse_id = o.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = o.organization_id AND t.trader_id = o.trader_id
            INNER JOIN unit_master u ON u.organization_id = o.organization_id AND u.unit_id = o.unit_id
            LEFT JOIN warehouse_receipt wr ON wr.organization_id = o.organization_id AND wr.receipt_id = o.receipt_id
            {whereSql}
            ORDER BY o.outward_date DESC, o.outward_id DESC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new
        {
            OrgId = orgId,
            filter.TraderId,
            filter.WarehouseId,
            Status = status,
            filter.FromDate,
            filter.ToDate,
            SearchPattern = searchPattern,
            PageSize = pageSize,
            Offset = offset
        };

        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<OutwardDto>(listSql, param, cancellationToken: ct);
        return PagedResult<OutwardDto>.Create(items, total, page, pageSize);
    }

    public Task<IReadOnlyList<AvailableLotAllocationDto>> GetAvailableAllocationsAsync(
        long traderId, long? warehouseId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                l.lot_id, l.lot_no,
                la.allocation_id,
                la.warehouse_id, w.warehouse_name,
                la.godown_id, g.godown_name,
                la.stack_id, s.stack_code, s.stack_name,
                gr.grain_name, u.unit_code,
                la.available_bags, la.available_weight
            FROM lot_allocation la
            INNER JOIN lot_master l ON l.organization_id = la.organization_id AND l.lot_id = la.lot_id
            INNER JOIN warehouse_master w ON w.organization_id = la.organization_id AND w.warehouse_id = la.warehouse_id
            INNER JOIN godown_master g ON g.organization_id = la.organization_id AND g.godown_id = la.godown_id
            INNER JOIN stack_master s ON s.organization_id = la.organization_id AND s.stack_id = la.stack_id
            INNER JOIN grain_master gr ON gr.organization_id = l.organization_id AND gr.grain_id = l.grain_id
            INNER JOIN unit_master u ON u.organization_id = la.organization_id AND u.unit_id = la.unit_id
            WHERE la.organization_id = @OrgId
              AND l.trader_id = @TraderId
              AND (@WarehouseId::BIGINT IS NULL OR la.warehouse_id = @WarehouseId)
              AND l.is_cancelled = FALSE
              AND la.is_cancelled = FALSE
              AND la.available_weight > 0
              AND l.available_weight > 0
            ORDER BY l.lot_no ASC, g.godown_name ASC, s.stack_code ASC;
            """;

        return _dbHelper.QueryAsync<AvailableLotAllocationDto>(
            sql, new { OrgId = _tenant.OrganizationId, TraderId = traderId, WarehouseId = warehouseId }, cancellationToken: ct);
    }

    public async Task<OutwardDto> GetByIdAsync(long outwardId, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;

        const string headerSql = """
            SELECT
                o.outward_id, o.organization_id, org.organization_name,
                o.outward_no, o.outward_date,
                o.warehouse_id, w.warehouse_name,
                CONCAT_WS(', ', w.address_line1, w.city, w.state, w.pincode) AS warehouse_address,
                o.trader_id, t.business_name AS trader_name, t.mobile_no AS trader_mobile,
                o.receipt_id, wr.receipt_no, o.release_type,
                o.delivery_order_no, o.authorized_person, o.vehicle_no,
                o.driver_name, o.driver_mobile,
                o.total_bags, o.total_gross_weight, o.total_tare_weight, o.total_net_weight,
                u.unit_code, o.remarks, o.outward_status, o.approval_status,
                o.is_cancelled, o.cancellation_reason, o.created_on
            FROM outward_transaction o
            INNER JOIN organization_master org ON org.organization_id = o.organization_id
            INNER JOIN warehouse_master w ON w.organization_id = o.organization_id AND w.warehouse_id = o.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = o.organization_id AND t.trader_id = o.trader_id
            INNER JOIN unit_master u ON u.organization_id = o.organization_id AND u.unit_id = o.unit_id
            LEFT JOIN warehouse_receipt wr ON wr.organization_id = o.organization_id AND wr.receipt_id = o.receipt_id
            WHERE o.organization_id = @OrgId AND o.outward_id = @OutwardId;
            """;

        var header = await _dbHelper.QueryFirstOrDefaultAsync<OutwardDto>(
            headerSql, new { OrgId = orgId, OutwardId = outwardId }, cancellationToken: ct)
            ?? throw new NotFoundException("Outward transaction not found in your organization.");

        const string detailsSql = """
            SELECT
                od.outward_detail_id, od.lot_id, l.lot_no, od.allocation_id,
                od.warehouse_id, w.warehouse_name, od.godown_id, g.godown_name,
                od.stack_id, s.stack_code, gr.grain_name, u.unit_code,
                od.requested_bags, od.released_bags, od.requested_weight, od.released_weight,
                od.shrinkage_weight, od.line_status
            FROM outward_detail od
            INNER JOIN lot_master l ON l.organization_id = od.organization_id AND l.lot_id = od.lot_id
            INNER JOIN warehouse_master w ON w.organization_id = od.organization_id AND w.warehouse_id = od.warehouse_id
            INNER JOIN godown_master g ON g.organization_id = od.organization_id AND g.godown_id = od.godown_id
            INNER JOIN stack_master s ON s.organization_id = od.organization_id AND s.stack_id = od.stack_id
            INNER JOIN grain_master gr ON gr.organization_id = od.organization_id AND gr.grain_id = od.grain_id
            INNER JOIN unit_master u ON u.organization_id = od.organization_id AND u.unit_id = od.unit_id
            WHERE od.organization_id = @OrgId AND od.outward_id = @OutwardId
            ORDER BY od.outward_detail_id ASC;
            """;

        var details = await _dbHelper.QueryAsync<OutwardDetailDto>(
            detailsSql, new { OrgId = orgId, OutwardId = outwardId }, cancellationToken: ct);

        const string passSql = """
            SELECT
                gp.gate_pass_id, gp.gate_pass_no, gp.gate_pass_type, gp.outward_id, o.outward_no,
                w.warehouse_name, CONCAT_WS(', ', w.address_line1, w.city, w.state, w.pincode) AS warehouse_address,
                t.business_name AS trader_name, gp.vehicle_no, gp.driver_name, gp.driver_mobile,
                gp.total_bags, gp.total_weight, u.unit_code, gp.issued_on, gp.valid_until,
                gp.security_guard_name, gp.gate_pass_status, gp.is_cancelled
            FROM gate_pass gp
            INNER JOIN outward_transaction o ON o.organization_id = gp.organization_id AND o.outward_id = gp.outward_id
            INNER JOIN warehouse_master w ON w.organization_id = gp.organization_id AND w.warehouse_id = gp.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = o.organization_id AND t.trader_id = o.trader_id
            INNER JOIN unit_master u ON u.organization_id = gp.organization_id AND u.unit_id = gp.unit_id
            WHERE gp.organization_id = @OrgId AND gp.outward_id = @OutwardId AND gp.is_cancelled = FALSE
            LIMIT 1;
            """;

        var gatePass = await _dbHelper.QueryFirstOrDefaultAsync<GatePassDto>(
            passSql, new { OrgId = orgId, OutwardId = outwardId }, cancellationToken: ct);

        return new OutwardDto
        {
            OutwardId = header.OutwardId,
            OrganizationId = header.OrganizationId,
            OrganizationName = header.OrganizationName,
            OutwardNo = header.OutwardNo,
            OutwardDate = header.OutwardDate,
            WarehouseId = header.WarehouseId,
            WarehouseName = header.WarehouseName,
            WarehouseAddress = header.WarehouseAddress,
            TraderId = header.TraderId,
            TraderName = header.TraderName,
            TraderMobile = header.TraderMobile,
            ReceiptId = header.ReceiptId,
            ReceiptNo = header.ReceiptNo,
            ReleaseType = header.ReleaseType,
            DeliveryOrderNo = header.DeliveryOrderNo,
            AuthorizedPerson = header.AuthorizedPerson,
            VehicleNo = header.VehicleNo,
            DriverName = header.DriverName,
            DriverMobile = header.DriverMobile,
            TotalBags = header.TotalBags,
            TotalGrossWeight = header.TotalGrossWeight,
            TotalTareWeight = header.TotalTareWeight,
            TotalNetWeight = header.TotalNetWeight,
            UnitCode = header.UnitCode,
            Remarks = header.Remarks,
            OutwardStatus = header.OutwardStatus,
            ApprovalStatus = header.ApprovalStatus,
            IsCancelled = header.IsCancelled,
            CancellationReason = header.CancellationReason,
            GatePassNo = gatePass?.GatePassNo,
            CreatedOn = header.CreatedOn,
            Details = details,
            GatePass = gatePass
        };
    }

    public async Task<OutwardDto> CreateAsync(CreateOutwardRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        OutwardValidationRules.ValidateNoDuplicateLines(
            request.Lines.Select(l => (l.LotId, l.AllocationId)).ToList());

        var outwardId = await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var resolved = new List<(AllocLookupRow Row, CreateOutwardLineDto Line)>();

            foreach (var line in request.Lines)
            {
                const string lookupSql = """
                    SELECT
                        l.lot_id, l.lot_no, l.trader_id, l.warehouse_id, l.grain_id, l.unit_id,
                        l.available_bags AS lot_available_bags, l.available_weight AS lot_available_weight,
                        l.lot_status, l.is_cancelled AS lot_cancelled,
                        la.allocation_id, la.godown_id, la.stack_id, s.stack_code,
                        la.available_bags AS alloc_available_bags, la.available_weight AS alloc_available_weight,
                        la.is_cancelled AS alloc_cancelled,
                        s.current_bags AS stack_current_bags, s.current_weight AS stack_current_weight
                    FROM lot_allocation la
                    INNER JOIN lot_master l ON l.organization_id = la.organization_id AND l.lot_id = la.lot_id
                    INNER JOIN stack_master s ON s.organization_id = la.organization_id AND s.stack_id = la.stack_id
                    WHERE la.organization_id = @OrgId
                      AND la.lot_id = @LotId
                      AND la.allocation_id = @AllocationId;
                    """;

                var row = await _dbHelper.QueryFirstOrDefaultAsync<AllocLookupRow>(
                    lookupSql, new { OrgId = orgId, line.LotId, line.AllocationId }, tx, cancellationToken: ct)
                    ?? throw new NotFoundException($"Lot {line.LotId} / Allocation {line.AllocationId} not found.");

                if (row.TraderId != request.TraderId || row.WarehouseId != request.WarehouseId)
                {
                    throw new AppException($"Lot '{row.LotNo}' does not belong to the selected Trader and Warehouse.");
                }
                if (string.Equals(row.LotStatus, "ON_HOLD", StringComparison.OrdinalIgnoreCase))
                {
                    throw new AppException($"Lot '{row.LotNo}' is currently ON_HOLD and cannot be released.");
                }

                // Block outward if lot is covered by any active PLEDGED warehouse receipt (C-4)
                var pledgedReceiptNo = await _dbHelper.ExecuteScalarAsync<string?>("""
                    SELECT wr.receipt_no
                    FROM receipt_detail rd
                    INNER JOIN warehouse_receipt wr ON wr.organization_id = rd.organization_id AND wr.receipt_id = rd.receipt_id
                    WHERE rd.organization_id = @OrgId AND rd.lot_id = @LotId
                      AND wr.is_cancelled = FALSE AND rd.line_status <> 'CANCELLED'
                      AND wr.pledge_status = 'PLEDGED'
                    LIMIT 1;
                    """, new { OrgId = orgId, line.LotId }, tx, cancellationToken: ct);
                if (!string.IsNullOrWhiteSpace(pledgedReceiptNo))
                {
                    throw new AppException($"Lot '{row.LotNo}' is pledged under Warehouse Receipt '{pledgedReceiptNo}' and cannot be released until unpledged.");
                }

                OutwardValidationRules.ValidateSufficientStock(
                    row.LotNo, row.StackCode, row.LotCancelled, row.AllocCancelled,
                    row.LotAvailableWeight, row.LotAvailableBags,
                    row.AllocAvailableWeight, row.AllocAvailableBags,
                    row.StackCurrentWeight, row.StackCurrentBags,
                    line.RequestedWeight, line.RequestedBags);

                resolved.Add((row, line));
            }

            var unitId = resolved[0].Row.UnitId;
            if (resolved.Any(x => x.Row.UnitId != unitId))
            {
                throw new AppException("All outward lines must share the same weight unit.");
            }

            if (request.ReceiptId.HasValue)
            {
                var rcpt = await _dbHelper.QueryFirstOrDefaultAsync<(long TraderId, long WarehouseId, string PledgeStatus, bool IsCancelled)?>(
                    "SELECT trader_id, warehouse_id, pledge_status, is_cancelled FROM warehouse_receipt WHERE organization_id = @OrgId AND receipt_id = @ReceiptId;",
                    new { OrgId = orgId, ReceiptId = request.ReceiptId.Value }, tx, cancellationToken: ct)
                    ?? throw new NotFoundException("Referenced warehouse receipt not found in your organization.");
                if (rcpt.IsCancelled) throw new AppException("Referenced warehouse receipt is cancelled.");
                if (rcpt.TraderId != request.TraderId || rcpt.WarehouseId != request.WarehouseId)
                    throw new AppException("Referenced warehouse receipt does not belong to the selected Trader and Warehouse.");
                if (rcpt.PledgeStatus == "PLEDGED")
                    throw new AppException("Cannot release stock against a PLEDGED warehouse receipt.");
            }

            var totalBags = request.Lines.Sum(l => l.RequestedBags);
            var totalNetWeight = Math.Round(request.Lines.Sum(l => l.RequestedWeight), 3);
            var allFull = resolved.All(x =>
                x.Line.RequestedWeight >= x.Row.LotAvailableWeight && x.Line.RequestedBags >= x.Row.LotAvailableBags);
            var releaseType = OutwardValidationRules.ComputeReleaseType(allFull);
            var outwardNo = await GenerateSequenceNoAsync(orgId, "OUT", request.OutwardDate.Year, "outward_transaction", "outward_no", 60000L, tx, ct);

            const string insertHeaderSql = """
                INSERT INTO outward_transaction (
                    organization_id, outward_no, outward_date, warehouse_id, trader_id, receipt_id,
                    release_type, delivery_order_no, authorized_person, vehicle_no, driver_name, driver_mobile,
                    total_bags, total_gross_weight, total_tare_weight, total_net_weight, unit_id,
                    remarks, idempotency_key, outward_status, approval_status, created_by
                )
                VALUES (
                    @OrgId, @OutwardNo, @OutwardDate, @WarehouseId, @TraderId, @ReceiptId,
                    @ReleaseType, @DeliveryOrderNo, @AuthorizedPerson, @VehicleNo, @DriverName, @DriverMobile,
                    @TotalBags, 0.000, 0.000, @TotalNetWeight, @UnitId,
                    @Remarks, @IdempotencyKey, 'PENDING_APPROVAL', 'PENDING', @UserId
                )
                RETURNING outward_id;
                """;

            var newOutwardId = await _dbHelper.ExecuteScalarAsync<long>(insertHeaderSql, new
            {
                OrgId = orgId,
                OutwardNo = outwardNo,
                request.OutwardDate,
                request.WarehouseId,
                request.TraderId,
                request.ReceiptId,
                ReleaseType = releaseType,
                DeliveryOrderNo = request.DeliveryOrderNo?.Trim(),
                AuthorizedPerson = request.AuthorizedPerson?.Trim(),
                VehicleNo = request.VehicleNo.Trim().ToUpperInvariant(),
                DriverName = request.DriverName?.Trim(),
                DriverMobile = request.DriverMobile?.Trim(),
                TotalBags = totalBags,
                TotalNetWeight = totalNetWeight,
                UnitId = unitId,
                Remarks = request.Remarks?.Trim(),
                IdempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim(),
                UserId = userId
            }, tx, cancellationToken: ct);

            const string insertDetailSql = """
                INSERT INTO outward_detail (
                    organization_id, outward_id, lot_id, allocation_id,
                    warehouse_id, godown_id, stack_id, grain_id, unit_id,
                    requested_bags, released_bags, requested_weight, released_weight,
                    shrinkage_weight, line_status, created_by
                )
                VALUES (
                    @OrgId, @OutwardId, @LotId, @AllocationId,
                    @WarehouseId, @GodownId, @StackId, @GrainId, @UnitId,
                    @RequestedBags, 0, @RequestedWeight, 0.000,
                    0.000, 'ACTIVE', @UserId
                );
                """;

            foreach (var (row, line) in resolved)
            {
                await _dbHelper.ExecuteAsync(insertDetailSql, new
                {
                    OrgId = orgId,
                    OutwardId = newOutwardId,
                    row.LotId,
                    row.AllocationId,
                    row.WarehouseId,
                    row.GodownId,
                    row.StackId,
                    row.GrainId,
                    row.UnitId,
                    line.RequestedBags,
                    line.RequestedWeight,
                    UserId = userId
                }, tx, cancellationToken: ct);
            }

            return newOutwardId;
        }, cancellationToken: ct);

        return await GetByIdAsync(outwardId, ct);
    }

    public async Task<OutwardDto> ApproveAsync(long outwardId, CancellationToken ct = default)
    {
        if (!_tenant.IsAdmin)
        {
            throw new ForbiddenException("Only organization administrators can approve outward grain releases.");
        }

        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            // Lock outward header FIRST to prevent duplicate approval / double deduction
            const string lockOutwardSql = """
                SELECT outward_id, outward_no, outward_date, warehouse_id, trader_id, receipt_id,
                       outward_status, is_cancelled
                FROM outward_transaction
                WHERE organization_id = @OrgId AND outward_id = @OutwardId
                FOR UPDATE;
                """;

            var outward = await _dbHelper.QueryFirstOrDefaultAsync<OutwardLockRow>(
                lockOutwardSql, new { OrgId = orgId, OutwardId = outwardId }, tx, cancellationToken: ct)
                ?? throw new NotFoundException("Outward transaction not found in your organization.");

            OutwardValidationRules.ValidateCanApprove(outward.OutwardStatus, outward.IsCancelled);

            // Deterministic ordering prevents deadlocks during simultaneous outward approvals
            const string detailsSql = """
                SELECT outward_detail_id, lot_id, allocation_id, warehouse_id, godown_id, stack_id,
                       grain_id, unit_id, requested_bags, requested_weight
                FROM outward_detail
                WHERE organization_id = @OrgId AND outward_id = @OutwardId
                ORDER BY lot_id ASC, allocation_id ASC, godown_id ASC, stack_id ASC;
                """;

            var lines = await _dbHelper.QueryAsync<OutwardDetailLockRow>(
                detailsSql, new { OrgId = orgId, OutwardId = outwardId }, tx, cancellationToken: ct);

            var allLotsClosed = true;
            var touchedReceiptIds = new HashSet<long>();
            if (outward.ReceiptId.HasValue) touchedReceiptIds.Add(outward.ReceiptId.Value);

            foreach (var line in lines)
            {
                // Lock lot -> allocation -> godown -> stack in strict hierarchy order (with unit factors for C-3)
                var lot = await _dbHelper.QueryFirstOrDefaultAsync<LotStockRow>("""
                    SELECT l.lot_no, l.available_bags, l.available_weight, l.released_bags, l.released_weight,
                           l.lot_status, l.is_cancelled, u.base_factor_kg AS unit_factor_kg
                    FROM lot_master l
                    JOIN unit_master u ON u.organization_id = l.organization_id AND u.unit_id = l.unit_id
                    WHERE l.organization_id = @OrgId AND l.lot_id = @LotId FOR UPDATE OF l;
                    """, new { OrgId = orgId, line.LotId }, tx, cancellationToken: ct)
                    ?? throw new NotFoundException($"Lot {line.LotId} not found.");

                if (string.Equals(lot.LotStatus, "ON_HOLD", StringComparison.OrdinalIgnoreCase))
                {
                    throw new AppException($"Lot '{lot.LotNo}' is ON_HOLD and cannot be released.");
                }

                // Lock any active receipt covering this lot even if outward.ReceiptId was omitted (C-4)
                var activeReceipt = await _dbHelper.QueryFirstOrDefaultAsync<(long ReceiptId, string ReceiptNo, string PledgeStatus)?>(
                    """
                    SELECT wr.receipt_id, wr.receipt_no, wr.pledge_status
                    FROM receipt_detail rd
                    INNER JOIN warehouse_receipt wr ON wr.organization_id = rd.organization_id AND wr.receipt_id = rd.receipt_id
                    WHERE rd.organization_id = @OrgId AND rd.lot_id = @LotId
                      AND wr.is_cancelled = FALSE AND rd.line_status <> 'CANCELLED'
                    FOR UPDATE OF wr, rd
                    LIMIT 1;
                    """, new { OrgId = orgId, line.LotId }, tx, cancellationToken: ct);
                if (activeReceipt.HasValue && activeReceipt.Value.PledgeStatus == "PLEDGED")
                {
                    throw new AppException($"Lot '{lot.LotNo}' is pledged under Warehouse Receipt '{activeReceipt.Value.ReceiptNo}' and cannot be released.");
                }

                var alloc = await _dbHelper.QueryFirstOrDefaultAsync<AllocStockRow>("""
                    SELECT available_bags, available_weight, released_bags, released_weight, is_cancelled
                    FROM lot_allocation WHERE organization_id = @OrgId AND allocation_id = @AllocationId FOR UPDATE;
                    """, new { OrgId = orgId, line.AllocationId }, tx, cancellationToken: ct)
                    ?? throw new NotFoundException($"Allocation {line.AllocationId} not found.");

                var godownFactor = await _dbHelper.ExecuteScalarAsync<decimal>("""
                    SELECT u.base_factor_kg
                    FROM godown_master g
                    JOIN unit_master u ON u.organization_id = g.organization_id AND u.unit_id = g.capacity_unit_id
                    WHERE g.organization_id = @OrgId AND g.godown_id = @GodownId FOR UPDATE OF g;
                    """, new { OrgId = orgId, line.GodownId }, tx, cancellationToken: ct);

                var stack = await _dbHelper.QueryFirstOrDefaultAsync<StackStockRow>("""
                    SELECT s.stack_code, s.max_bags, s.max_weight, s.current_bags, s.current_weight,
                           u.base_factor_kg AS capacity_factor_kg
                    FROM stack_master s
                    JOIN unit_master u ON u.organization_id = s.organization_id AND u.unit_id = s.capacity_unit_id
                    WHERE s.organization_id = @OrgId AND s.stack_id = @StackId FOR UPDATE OF s;
                    """, new { OrgId = orgId, line.StackId }, tx, cancellationToken: ct)
                    ?? throw new NotFoundException($"Stack {line.StackId} not found.");

                var weightInStackUnit = UnitConversionHelper.ConvertWeight(line.RequestedWeight, lot.UnitFactorKg, stack.CapacityFactorKg);
                var weightInGodownUnit = UnitConversionHelper.ConvertWeight(line.RequestedWeight, lot.UnitFactorKg, godownFactor);

                // Re-validate under row locks against latest committed stock
                OutwardValidationRules.ValidateSufficientStock(
                    lot.LotNo, stack.StackCode, lot.IsCancelled, alloc.IsCancelled,
                    lot.AvailableWeight, lot.AvailableBags,
                    alloc.AvailableWeight, alloc.AvailableBags,
                    stack.CurrentWeight, stack.CurrentBags,
                    weightInStackUnit, line.RequestedBags);

                // 1. Update Lot_Allocation
                var newAllocBags = alloc.AvailableBags - line.RequestedBags;
                var newAllocWeight = Math.Round(alloc.AvailableWeight - line.RequestedWeight, 3);
                await _dbHelper.ExecuteAsync("""
                    UPDATE lot_allocation
                    SET released_bags = released_bags + @Bags,
                        released_weight = released_weight + @Weight,
                        available_bags = @NewBags,
                        available_weight = @NewWeight,
                        allocation_status = @Status,
                        modified_by = @UserId
                    WHERE organization_id = @OrgId AND allocation_id = @AllocationId;
                    """,
                    new
                    {
                        Bags = line.RequestedBags, Weight = line.RequestedWeight,
                        NewBags = newAllocBags, NewWeight = newAllocWeight,
                        Status = OutwardValidationRules.ComputeAllocationStatusAfterRelease(newAllocWeight, newAllocBags),
                        UserId = userId, OrgId = orgId, line.AllocationId
                    }, tx, cancellationToken: ct);

                // 2. Update Lot_Master
                var newLotBags = lot.AvailableBags - line.RequestedBags;
                var newLotWeight = Math.Round(lot.AvailableWeight - line.RequestedWeight, 3);
                var lotStatus = OutwardValidationRules.ComputeLotStatusAfterRelease(newLotWeight, newLotBags);
                if (lotStatus != "CLOSED") allLotsClosed = false;

                await _dbHelper.ExecuteAsync("""
                    UPDATE lot_master
                    SET released_bags = released_bags + @Bags,
                        released_weight = released_weight + @Weight,
                        available_bags = @NewBags,
                        available_weight = @NewWeight,
                        lot_status = @Status,
                        modified_by = @UserId
                    WHERE organization_id = @OrgId AND lot_id = @LotId;
                    """,
                    new
                    {
                        Bags = line.RequestedBags, Weight = line.RequestedWeight,
                        NewBags = newLotBags, NewWeight = newLotWeight,
                        Status = lotStatus, UserId = userId, OrgId = orgId, line.LotId
                    }, tx, cancellationToken: ct);

                // 3. Update Stack_Master (unit-normalized)
                var newStackBags = stack.CurrentBags - line.RequestedBags;
                var newStackWeight = Math.Round(stack.CurrentWeight - weightInStackUnit, 3);
                await _dbHelper.ExecuteAsync("""
                    UPDATE stack_master
                    SET current_bags = @NewBags,
                        current_weight = @NewWeight,
                        stack_status = @Status,
                        modified_by = @UserId
                    WHERE organization_id = @OrgId AND stack_id = @StackId;
                    """,
                    new
                    {
                        NewBags = newStackBags, NewWeight = newStackWeight,
                        Status = OutwardValidationRules.ComputeStackStatusAfterChange(stack.MaxWeight, stack.MaxBags, newStackWeight, newStackBags),
                        UserId = userId, OrgId = orgId, line.StackId
                    }, tx, cancellationToken: ct);

                // 4. Update Godown_Master (unit-normalized)
                await _dbHelper.ExecuteAsync("""
                    UPDATE godown_master
                    SET occupied_capacity = GREATEST(occupied_capacity - @Weight, 0.000),
                        modified_by = @UserId
                    WHERE organization_id = @OrgId AND godown_id = @GodownId;
                    """,
                    new { Weight = weightInGodownUnit, UserId = userId, OrgId = orgId, line.GodownId }, tx, cancellationToken: ct);

                // 5. Update Outward_Detail line
                await _dbHelper.ExecuteAsync("""
                    UPDATE outward_detail
                    SET released_bags = @Bags, released_weight = @Weight,
                        line_status = 'DISPATCHED', modified_by = @UserId
                    WHERE organization_id = @OrgId AND outward_detail_id = @DetailId;
                    """,
                    new { Bags = line.RequestedBags, Weight = line.RequestedWeight, UserId = userId, OrgId = orgId, DetailId = line.OutwardDetailId },
                    tx, cancellationToken: ct);

                // 6. Auto-sync linked active Receipt_Detail even if ReceiptId was not passed (C-4)
                var targetReceiptId = activeReceipt?.ReceiptId ?? outward.ReceiptId;
                if (targetReceiptId.HasValue)
                {
                    touchedReceiptIds.Add(targetReceiptId.Value);
                    await _dbHelper.ExecuteAsync("""
                        UPDATE receipt_detail
                        SET released_bags = LEAST(released_bags + @Bags, receipt_bags),
                            released_weight = LEAST(released_weight + @Weight, receipt_weight),
                            line_status = CASE WHEN released_weight + @Weight >= receipt_weight THEN 'FULL_RELEASED' ELSE 'PARTIAL_RELEASED' END,
                            modified_by = @UserId
                        WHERE organization_id = @OrgId AND receipt_id = @ReceiptId AND lot_id = @LotId;
                        """,
                        new { Bags = line.RequestedBags, Weight = line.RequestedWeight, UserId = userId, OrgId = orgId, ReceiptId = targetReceiptId.Value, line.LotId },
                        tx, cancellationToken: ct);
                }

                // 7. Insert immutable Stock_Ledger OUT movement
                var balanceInLotUnit = UnitConversionHelper.ConvertWeight(newStackWeight, stack.CapacityFactorKg, lot.UnitFactorKg);
                var entryNo = await GenerateSequenceNoAsync(orgId, "STL", outward.OutwardDate.Year, "stock_ledger", "entry_no", 40000L, tx, ct);
                await _dbHelper.ExecuteAsync("""
                    INSERT INTO stock_ledger (
                        organization_id, entry_no, movement_date,
                        warehouse_id, godown_id, stack_id, trader_id, grain_id, lot_id, unit_id,
                        source_type, source_id, source_detail_id, movement_type,
                        bags_in, bags_out, weight_in, weight_out, balance_bags, balance_weight, remarks, created_by
                    )
                    VALUES (
                        @OrgId, @EntryNo, NOW(),
                        @WarehouseId, @GodownId, @StackId, @TraderId, @GrainId, @LotId, @UnitId,
                        'OUTWARD', @OutwardId, @DetailId, 'OUT',
                        0, @Bags, 0.000, @Weight, @BalanceBags, @BalanceWeight, @Remarks, @UserId
                    );
                    """,
                    new
                    {
                        OrgId = orgId, EntryNo = entryNo,
                        line.WarehouseId, line.GodownId, line.StackId, outward.TraderId,
                        line.GrainId, line.LotId, line.UnitId,
                        OutwardId = outwardId, DetailId = line.OutwardDetailId,
                        Bags = line.RequestedBags, Weight = line.RequestedWeight,
                        BalanceBags = newStackBags, BalanceWeight = balanceInLotUnit,
                        Remarks = $"Outward release {outward.OutwardNo} ({lot.LotNo})",
                        UserId = userId
                    }, tx, cancellationToken: ct);
            }

            foreach (var rId in touchedReceiptIds)
            {
                await _dbHelper.ExecuteAsync("""
                    UPDATE warehouse_receipt wr
                    SET receipt_status = CASE
                        WHEN NOT EXISTS (
                            SELECT 1 FROM receipt_detail rd
                            WHERE rd.organization_id = wr.organization_id AND rd.receipt_id = wr.receipt_id
                              AND rd.line_status <> 'CANCELLED'
                              AND rd.released_weight < rd.receipt_weight
                        ) THEN 'FULL_RELEASED'
                        WHEN EXISTS (
                            SELECT 1 FROM receipt_detail rd
                            WHERE rd.organization_id = wr.organization_id AND rd.receipt_id = wr.receipt_id
                              AND rd.released_weight > 0
                        ) THEN 'PARTIAL_RELEASED'
                        ELSE 'ISSUED'
                    END,
                    modified_by = @UserId
                    WHERE wr.organization_id = @OrgId AND wr.receipt_id = @ReceiptId;
                    """, new { UserId = userId, OrgId = orgId, ReceiptId = rId }, tx, cancellationToken: ct);
            }

            await _dbHelper.ExecuteAsync("""
                UPDATE outward_transaction
                SET outward_status = 'APPROVED',
                    approval_status = 'APPROVED',
                    release_type = @ReleaseType,
                    approved_by = @UserId,
                    approved_on = NOW(),
                    modified_by = @UserId
                WHERE organization_id = @OrgId AND outward_id = @OutwardId;
                """,
                new { ReleaseType = OutwardValidationRules.ComputeReleaseType(allLotsClosed), UserId = userId, OrgId = orgId, OutwardId = outwardId },
                tx, cancellationToken: ct);

            return true;
        }, IsolationLevel.ReadCommitted, ct);

        return await GetByIdAsync(outwardId, ct);
    }

    public async Task<GatePassDto> GenerateGatePassAsync(
        long outwardId, GenerateGatePassRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var outward = await _dbHelper.QueryFirstOrDefaultAsync<GatePassSourceRow>("""
                SELECT outward_id, outward_no, outward_date, warehouse_id, vehicle_no, driver_name, driver_mobile,
                       total_bags, total_net_weight, unit_id, outward_status, is_cancelled
                FROM outward_transaction
                WHERE organization_id = @OrgId AND outward_id = @OutwardId
                FOR UPDATE;
                """, new { OrgId = orgId, OutwardId = outwardId }, tx, cancellationToken: ct)
                ?? throw new NotFoundException("Outward transaction not found.");

            if (outward.IsCancelled) throw new AppException("Cannot generate a gate pass for a cancelled outward.");
            if (outward.OutwardStatus is not ("APPROVED" or "DISPATCHED"))
            {
                throw new AppException("Outward must be approved before generating a gate pass.");
            }

            var exists = await _dbHelper.ExecuteScalarAsync<bool>(
                "SELECT EXISTS (SELECT 1 FROM gate_pass WHERE organization_id = @OrgId AND outward_id = @OutwardId AND is_cancelled = FALSE);",
                new { OrgId = orgId, OutwardId = outwardId }, tx, cancellationToken: ct);
            if (exists) throw new ConflictException($"An active gate pass already exists for {outward.OutwardNo}.");

            var passNo = await GenerateSequenceNoAsync(orgId, "GP-OUT", outward.OutwardDate.Year, "gate_pass", "gate_pass_no", 70000L, tx, ct);

            await _dbHelper.ExecuteAsync("""
                INSERT INTO gate_pass (
                    organization_id, gate_pass_no, gate_pass_type, inward_id, outward_id,
                    warehouse_id, vehicle_no, driver_name, driver_mobile, total_bags, total_weight, unit_id,
                    issued_on, valid_until, security_guard_name, remarks, gate_pass_status, approval_status,
                    approved_by, approved_on, created_by
                )
                VALUES (
                    @OrgId, @PassNo, 'OUTWARD', NULL, @OutwardId,
                    @WarehouseId, @VehicleNo, @DriverName, @DriverMobile, @TotalBags, @TotalWeight, @UnitId,
                    NOW(), NOW() + INTERVAL '24 hours', @GuardName, @Remarks, 'ISSUED', 'APPROVED',
                    @UserId, NOW(), @UserId
                );
                """,
                new
                {
                    OrgId = orgId, PassNo = passNo, OutwardId = outwardId, outward.WarehouseId,
                    outward.VehicleNo, outward.DriverName, outward.DriverMobile, outward.TotalBags,
                    TotalWeight = outward.TotalNetWeight, outward.UnitId,
                    GuardName = request.SecurityGuardName?.Trim(), Remarks = request.Remarks?.Trim(), UserId = userId
                }, tx, cancellationToken: ct);

            await _dbHelper.ExecuteAsync(
                "UPDATE outward_transaction SET outward_status = 'DISPATCHED', modified_by = @UserId WHERE organization_id = @OrgId AND outward_id = @OutwardId;",
                new { UserId = userId, OrgId = orgId, OutwardId = outwardId }, tx, cancellationToken: ct);

            return true;
        }, cancellationToken: ct);

        var detail = await GetByIdAsync(outwardId, ct);
        return detail.GatePass!;
    }

    public async Task<OutwardDto> CancelAsync(long outwardId, CancelOutwardRequestDto request, CancellationToken ct = default)
    {
        if (!_tenant.IsAdmin)
        {
            throw new ForbiddenException("Only organization administrators can cancel outward transactions.");
        }

        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var outward = await _dbHelper.QueryFirstOrDefaultAsync<OutwardLockRow>("""
                SELECT outward_id, outward_no, outward_date, warehouse_id, trader_id, receipt_id,
                       outward_status, is_cancelled
                FROM outward_transaction
                WHERE organization_id = @OrgId AND outward_id = @OutwardId
                FOR UPDATE;
                """, new { OrgId = orgId, OutwardId = outwardId }, tx, cancellationToken: ct)
                ?? throw new NotFoundException("Outward transaction not found.");

            if (outward.IsCancelled) throw new AppException("Outward transaction is already cancelled.");

            // If stock was already deducted (APPROVED/DISPATCHED), reverse every line via immutable REVERSAL entries
            if (outward.OutwardStatus is "APPROVED" or "DISPATCHED")
            {
                var lines = await _dbHelper.QueryAsync<OutwardDetailLockRow>("""
                    SELECT outward_detail_id, lot_id, allocation_id, warehouse_id, godown_id, stack_id,
                           grain_id, unit_id, released_bags AS requested_bags, released_weight AS requested_weight
                    FROM outward_detail
                    WHERE organization_id = @OrgId AND outward_id = @OutwardId
                    ORDER BY lot_id ASC, allocation_id ASC, godown_id ASC, stack_id ASC;
                    """, new { OrgId = orgId, OutwardId = outwardId }, tx, cancellationToken: ct);

                var touchedReceiptsOnCancel = new HashSet<long>();
                if (outward.ReceiptId.HasValue) touchedReceiptsOnCancel.Add(outward.ReceiptId.Value);

                foreach (var line in lines)
                {
                    // Lock strictly in ApproveAsync order: lot -> allocation -> godown -> stack (H-11)
                    var lotRow = await _dbHelper.QueryFirstOrDefaultAsync<(decimal UnitFactorKg, long LotId)?>(
                        """
                        SELECT u.base_factor_kg AS unit_factor_kg, l.lot_id
                        FROM lot_master l
                        JOIN unit_master u ON u.organization_id = l.organization_id AND u.unit_id = l.unit_id
                        WHERE l.organization_id = @OrgId AND l.lot_id = @LotId FOR UPDATE OF l;
                        """, new { OrgId = orgId, line.LotId }, tx, cancellationToken: ct);
                    var lotFactor = lotRow?.UnitFactorKg ?? 100m;

                    await _dbHelper.ExecuteAsync(
                        "SELECT allocation_id FROM lot_allocation WHERE organization_id = @OrgId AND allocation_id = @AllocationId FOR UPDATE;",
                        new { OrgId = orgId, line.AllocationId }, tx, cancellationToken: ct);

                    var godownFactor = await _dbHelper.ExecuteScalarAsync<decimal>("""
                        SELECT u.base_factor_kg
                        FROM godown_master g
                        JOIN unit_master u ON u.organization_id = g.organization_id AND u.unit_id = g.capacity_unit_id
                        WHERE g.organization_id = @OrgId AND g.godown_id = @GodownId FOR UPDATE OF g;
                        """, new { OrgId = orgId, line.GodownId }, tx, cancellationToken: ct);

                    var stack = await _dbHelper.QueryFirstOrDefaultAsync<StackStockRow>("""
                        SELECT s.stack_code, s.max_bags, s.max_weight, s.current_bags, s.current_weight,
                               u.base_factor_kg AS capacity_factor_kg
                        FROM stack_master s
                        JOIN unit_master u ON u.organization_id = s.organization_id AND u.unit_id = s.capacity_unit_id
                        WHERE s.organization_id = @OrgId AND s.stack_id = @StackId FOR UPDATE OF s;
                        """, new { OrgId = orgId, line.StackId }, tx, cancellationToken: ct)!;

                    var weightInStackUnit = UnitConversionHelper.ConvertWeight(line.RequestedWeight, lotFactor, stack!.CapacityFactorKg);
                    var weightInGodownUnit = UnitConversionHelper.ConvertWeight(line.RequestedWeight, lotFactor, godownFactor);

                    await _dbHelper.ExecuteAsync("""
                        UPDATE lot_allocation
                        SET released_bags = GREATEST(released_bags - @Bags, 0),
                            released_weight = GREATEST(released_weight - @Weight, 0.000),
                            available_bags = available_bags + @Bags,
                            available_weight = available_weight + @Weight,
                            allocation_status = CASE WHEN released_weight - @Weight <= 0 THEN 'ACTIVE' ELSE 'PARTIAL' END,
                            modified_by = @UserId
                        WHERE organization_id = @OrgId AND allocation_id = @AllocationId;
                        """, new { Bags = line.RequestedBags, Weight = line.RequestedWeight, UserId = userId, OrgId = orgId, line.AllocationId }, tx, cancellationToken: ct);

                    await _dbHelper.ExecuteAsync("""
                        UPDATE lot_master
                        SET released_bags = GREATEST(released_bags - @Bags, 0),
                            released_weight = GREATEST(released_weight - @Weight, 0.000),
                            available_bags = available_bags + @Bags,
                            available_weight = available_weight + @Weight,
                            lot_status = CASE WHEN released_weight - @Weight <= 0 THEN 'ALLOCATED' ELSE 'PARTIAL_RELEASE' END,
                            modified_by = @UserId
                        WHERE organization_id = @OrgId AND lot_id = @LotId;
                        """, new { Bags = line.RequestedBags, Weight = line.RequestedWeight, UserId = userId, OrgId = orgId, line.LotId }, tx, cancellationToken: ct);

                    var restoredBags = stack.CurrentBags + line.RequestedBags;
                    var restoredWeight = Math.Round(stack.CurrentWeight + weightInStackUnit, 3);
                    await _dbHelper.ExecuteAsync("""
                        UPDATE stack_master
                        SET current_bags = @Bags, current_weight = @Weight, stack_status = @Status, modified_by = @UserId
                        WHERE organization_id = @OrgId AND stack_id = @StackId;
                        """,
                        new
                        {
                            Bags = restoredBags, Weight = restoredWeight,
                            Status = OutwardValidationRules.ComputeStackStatusAfterChange(stack.MaxWeight, stack.MaxBags, restoredWeight, restoredBags),
                            UserId = userId, OrgId = orgId, line.StackId
                        }, tx, cancellationToken: ct);

                    await _dbHelper.ExecuteAsync("""
                        UPDATE godown_master
                        SET occupied_capacity = occupied_capacity + @Weight, modified_by = @UserId
                        WHERE organization_id = @OrgId AND godown_id = @GodownId;
                        """, new { Weight = weightInGodownUnit, UserId = userId, OrgId = orgId, line.GodownId }, tx, cancellationToken: ct);

                    // Restore active receipt_detail even if outward.ReceiptId was omitted (H-11)
                    var activeReceiptId = outward.ReceiptId ?? await _dbHelper.ExecuteScalarAsync<long?>("""
                        SELECT wr.receipt_id
                        FROM receipt_detail rd
                        JOIN warehouse_receipt wr ON wr.organization_id = rd.organization_id AND wr.receipt_id = rd.receipt_id
                        WHERE rd.organization_id = @OrgId AND rd.lot_id = @LotId AND wr.is_cancelled = FALSE AND rd.line_status <> 'CANCELLED'
                        LIMIT 1;
                        """, new { OrgId = orgId, line.LotId }, tx, cancellationToken: ct);

                    if (activeReceiptId.HasValue)
                    {
                        touchedReceiptsOnCancel.Add(activeReceiptId.Value);
                        await _dbHelper.ExecuteAsync("""
                            UPDATE receipt_detail
                            SET released_bags = GREATEST(released_bags - @Bags, 0),
                                released_weight = GREATEST(released_weight - @Weight, 0.000),
                                line_status = CASE WHEN released_weight - @Weight <= 0 THEN 'ACTIVE' ELSE 'PARTIAL_RELEASED' END,
                                modified_by = @UserId
                            WHERE organization_id = @OrgId AND receipt_id = @ReceiptId AND lot_id = @LotId;
                            """, new { Bags = line.RequestedBags, Weight = line.RequestedWeight, UserId = userId, OrgId = orgId, ReceiptId = activeReceiptId.Value, line.LotId }, tx, cancellationToken: ct);
                    }

                    // Link Reversal_Of_Ledger_Id to original OUT ledger row
                    var origLedgerId = await _dbHelper.ExecuteScalarAsync<long?>("""
                        SELECT stock_ledger_id FROM stock_ledger
                        WHERE organization_id = @OrgId AND source_type = 'OUTWARD' AND source_id = @OutwardId AND source_detail_id = @DetailId AND movement_type = 'OUT'
                        LIMIT 1;
                        """, new { OrgId = orgId, OutwardId = outwardId, DetailId = line.OutwardDetailId }, tx, cancellationToken: ct);

                    var balanceInLotUnit = UnitConversionHelper.ConvertWeight(restoredWeight, stack.CapacityFactorKg, lotFactor);
                    // Immutable REVERSAL IN entry in Stock_Ledger
                    var entryNo = await GenerateSequenceNoAsync(orgId, "STL", DateTime.UtcNow.Year, "stock_ledger", "entry_no", 40000L, tx, ct);
                    await _dbHelper.ExecuteAsync("""
                        INSERT INTO stock_ledger (
                            organization_id, entry_no, movement_date,
                            warehouse_id, godown_id, stack_id, trader_id, grain_id, lot_id, unit_id,
                            source_type, source_id, source_detail_id, movement_type,
                            bags_in, bags_out, weight_in, weight_out, balance_bags, balance_weight,
                            reversal_of_ledger_id, remarks, created_by
                        )
                        VALUES (
                            @OrgId, @EntryNo, NOW(),
                            @WarehouseId, @GodownId, @StackId, @TraderId, @GrainId, @LotId, @UnitId,
                            'REVERSAL', @OutwardId, @DetailId, 'IN',
                            @Bags, 0, @Weight, 0.000, @BalanceBags, @BalanceWeight,
                            @ReversalOf, @Remarks, @UserId
                        );
                        """,
                        new
                        {
                            OrgId = orgId, EntryNo = entryNo,
                            line.WarehouseId, line.GodownId, line.StackId, outward.TraderId,
                            line.GrainId, line.LotId, line.UnitId,
                            OutwardId = outwardId, DetailId = line.OutwardDetailId,
                            Bags = line.RequestedBags, Weight = line.RequestedWeight,
                            BalanceBags = restoredBags, BalanceWeight = balanceInLotUnit,
                            ReversalOf = origLedgerId,
                            Remarks = $"Reversal of cancelled outward {outward.OutwardNo}: {request.Reason.Trim()}",
                            UserId = userId
                        }, tx, cancellationToken: ct);
                }

                // Recompute warehouse_receipt.receipt_status after reversal (H-11)
                foreach (var rId in touchedReceiptsOnCancel)
                {
                    await _dbHelper.ExecuteAsync("""
                        UPDATE warehouse_receipt wr
                        SET receipt_status = CASE
                            WHEN NOT EXISTS (
                                SELECT 1 FROM receipt_detail rd
                                WHERE rd.organization_id = wr.organization_id AND rd.receipt_id = wr.receipt_id
                                  AND rd.line_status <> 'CANCELLED' AND rd.released_weight < rd.receipt_weight
                            ) THEN 'FULL_RELEASED'
                            WHEN EXISTS (
                                SELECT 1 FROM receipt_detail rd
                                WHERE rd.organization_id = wr.organization_id AND rd.receipt_id = wr.receipt_id
                                  AND rd.released_weight > 0
                            ) THEN 'PARTIAL_RELEASED'
                            ELSE 'ISSUED'
                        END,
                        modified_by = @UserId
                        WHERE wr.organization_id = @OrgId AND wr.receipt_id = @ReceiptId;
                        """, new { UserId = userId, OrgId = orgId, ReceiptId = rId }, tx, cancellationToken: ct);
                }

                await _dbHelper.ExecuteAsync("""
                    UPDATE gate_pass
                    SET gate_pass_status = 'CANCELLED', is_cancelled = TRUE,
                        cancelled_by = @UserId, cancelled_on = NOW(), cancellation_reason = @Reason, modified_by = @UserId
                    WHERE organization_id = @OrgId AND outward_id = @OutwardId AND is_cancelled = FALSE;
                    """, new { UserId = userId, Reason = request.Reason.Trim(), OrgId = orgId, OutwardId = outwardId }, tx, cancellationToken: ct);
            }

            await _dbHelper.ExecuteAsync("""
                UPDATE outward_detail SET line_status = 'CANCELLED', modified_by = @UserId
                WHERE organization_id = @OrgId AND outward_id = @OutwardId;
                """, new { UserId = userId, OrgId = orgId, OutwardId = outwardId }, tx, cancellationToken: ct);

            await _dbHelper.ExecuteAsync("""
                UPDATE outward_transaction
                SET outward_status = 'CANCELLED', is_cancelled = TRUE,
                    cancelled_by = @UserId, cancelled_on = NOW(), cancellation_reason = @Reason, modified_by = @UserId
                WHERE organization_id = @OrgId AND outward_id = @OutwardId;
                """, new { UserId = userId, Reason = request.Reason.Trim(), OrgId = orgId, OutwardId = outwardId }, tx, cancellationToken: ct);

            return true;
        }, cancellationToken: ct);

        return await GetByIdAsync(outwardId, ct);
    }

    public async Task<(byte[] PdfBytes, string FileName)> GenerateOutwardPdfAsync(long outwardId, CancellationToken ct = default)
    {
        var outward = await GetByIdAsync(outwardId, ct);
        var branding = await OrganizationBrandingLoader.LoadForPdfAsync(_dbHelper, outward.OrganizationId, null, ct);
        return (OutwardPdfGenerator.GenerateOutwardNote(outward, branding), $"{outward.OutwardNo}.pdf");
    }

    public async Task<(byte[] PdfBytes, string FileName)> GenerateGatePassPdfAsync(long outwardId, CancellationToken ct = default)
    {
        var outward = await GetByIdAsync(outwardId, ct);
        if (outward.GatePass is null)
        {
            throw new AppException("No active gate pass exists for this outward. Generate the gate pass first.");
        }
        var token = await _dbHelper.ExecuteScalarAsync<Guid?>(
            "SELECT verification_token FROM gate_pass WHERE organization_id = @OrgId AND gate_pass_id = @GatePassId;",
            new { OrgId = outward.OrganizationId, GatePassId = outward.GatePass.GatePassId }, cancellationToken: ct);
        var baseUrl = OrganizationBrandingLoader.ResolvePublicBaseUrl(_configuration, _httpContextAccessor);
        var verifyUrl = token.HasValue ? $"{baseUrl}/verify/gatepass/{token.Value}" : null;
        var branding = await OrganizationBrandingLoader.LoadForPdfAsync(_dbHelper, outward.OrganizationId, verifyUrl, ct);
        return (OutwardPdfGenerator.GenerateGatePass(outward.GatePass, outward, branding), $"{outward.GatePass.GatePassNo}.pdf");
    }

    private async Task<string> GenerateSequenceNoAsync(
        long orgId, string prefixCode, int year, string tableName, string columnName, long lockOffset,
        IDbTransaction tx, CancellationToken ct)
    {
        await _dbHelper.ExecuteAsync(
            "SELECT pg_advisory_xact_lock(@LockKey);",
            new { LockKey = (orgId * 100000L) + lockOffset + year }, tx, cancellationToken: ct);

        var prefix = $"{prefixCode}-{year}-";
        var partIndex = prefixCode.Contains('-') ? 4 : 3;
        var sql = $"""
            SELECT COALESCE(MAX(CAST(SPLIT_PART({columnName}, '-', {partIndex}) AS INT)), 0) + 1
            FROM {tableName}
            WHERE organization_id = @OrgId
              AND {columnName} LIKE @Prefix
              AND SPLIT_PART({columnName}, '-', {partIndex}) ~ '^[0-9]+$';
            """;

        var next = await _dbHelper.ExecuteScalarAsync<int>(
            sql, new { OrgId = orgId, Prefix = $"{prefix}%" }, tx, cancellationToken: ct);
        return $"{prefix}{next:D6}";
    }

    private sealed class AllocLookupRow
    {
        public long LotId { get; init; }
        public string LotNo { get; init; } = string.Empty;
        public long TraderId { get; init; }
        public long WarehouseId { get; init; }
        public long GrainId { get; init; }
        public long UnitId { get; init; }
        public int LotAvailableBags { get; init; }
        public decimal LotAvailableWeight { get; init; }
        public bool LotCancelled { get; init; }
        public long AllocationId { get; init; }
        public long GodownId { get; init; }
        public long StackId { get; init; }
        public string StackCode { get; init; } = string.Empty;
        public int AllocAvailableBags { get; init; }
        public decimal AllocAvailableWeight { get; init; }
        public bool AllocCancelled { get; init; }
        public string LotStatus { get; init; } = string.Empty;
        public int StackCurrentBags { get; init; }
        public decimal StackCurrentWeight { get; init; }
    }

    private sealed class OutwardLockRow
    {
        public long OutwardId { get; init; }
        public string OutwardNo { get; init; } = string.Empty;
        public DateOnly OutwardDate { get; init; }
        public long WarehouseId { get; init; }
        public long TraderId { get; init; }
        public long? ReceiptId { get; init; }
        public string OutwardStatus { get; init; } = string.Empty;
        public bool IsCancelled { get; init; }
    }

    private sealed class GatePassSourceRow
    {
        public long OutwardId { get; init; }
        public string OutwardNo { get; init; } = string.Empty;
        public DateOnly OutwardDate { get; init; }
        public long WarehouseId { get; init; }
        public string VehicleNo { get; init; } = string.Empty;
        public string? DriverName { get; init; }
        public string? DriverMobile { get; init; }
        public int TotalBags { get; init; }
        public decimal TotalNetWeight { get; init; }
        public long UnitId { get; init; }
        public string OutwardStatus { get; init; } = string.Empty;
        public bool IsCancelled { get; init; }
    }

    private sealed class OutwardDetailLockRow
    {
        public long OutwardDetailId { get; init; }
        public long LotId { get; init; }
        public long AllocationId { get; init; }
        public long WarehouseId { get; init; }
        public long GodownId { get; init; }
        public long StackId { get; init; }
        public long GrainId { get; init; }
        public long UnitId { get; init; }
        public int RequestedBags { get; init; }
        public decimal RequestedWeight { get; init; }
    }

    private sealed class LotStockRow
    {
        public string LotNo { get; init; } = string.Empty;
        public int AvailableBags { get; init; }
        public decimal AvailableWeight { get; init; }
        public int ReleasedBags { get; init; }
        public decimal ReleasedWeight { get; init; }
        public string LotStatus { get; init; } = string.Empty;
        public decimal UnitFactorKg { get; init; } = 100m;
        public bool IsCancelled { get; init; }
    }

    private sealed class AllocStockRow
    {
        public int AvailableBags { get; init; }
        public decimal AvailableWeight { get; init; }
        public int ReleasedBags { get; init; }
        public decimal ReleasedWeight { get; init; }
        public bool IsCancelled { get; init; }
    }

    private sealed class StackStockRow
    {
        public string StackCode { get; init; } = string.Empty;
        public int MaxBags { get; init; }
        public decimal MaxWeight { get; init; }
        public int CurrentBags { get; init; }
        public decimal CurrentWeight { get; init; }
        public decimal CapacityFactorKg { get; init; } = 100m;
    }
}
