using System.Data;
using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

/// <summary>
/// Manages Grain Inward entries and weighment slips inside PostgreSQL transactions.
/// Authoritative formula: Net Weight = Gross Weight - Tare Weight (no negative weights permitted).
/// </summary>
public sealed class InwardManager : IInwardManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;

    public InwardManager(IDbHelper dbHelper, ICurrentTenantService tenant)
    {
        _dbHelper = dbHelper;
        _tenant = tenant;
    }

    public async Task<PagedResult<InwardDto>> GetPagedAsync(InwardFilterDto filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var orgId = _tenant.OrganizationId;
        var searchPattern = string.IsNullOrWhiteSpace(filter.Search) ? null : $"%{filter.Search.Trim()}%";
        var vehiclePattern = string.IsNullOrWhiteSpace(filter.VehicleNo) ? null : $"%{filter.VehicleNo.Trim()}%";
        var status = string.IsNullOrWhiteSpace(filter.Status) ? null : filter.Status.Trim().ToUpperInvariant();

        const string whereClause = """
            WHERE i.organization_id = @OrgId
              AND (@TraderId::BIGINT IS NULL OR i.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR i.warehouse_id = @WarehouseId)
              AND (@FromDate::DATE IS NULL OR i.inward_date >= @FromDate)
              AND (@ToDate::DATE IS NULL OR i.inward_date <= @ToDate)
              AND (@Status::TEXT IS NULL OR i.inward_status = @Status)
              AND (@VehiclePattern::TEXT IS NULL OR i.vehicle_no ILIKE @VehiclePattern)
              AND (@SearchPattern::TEXT IS NULL OR
                   i.inward_no ILIKE @SearchPattern OR
                   i.vehicle_no ILIKE @SearchPattern OR
                   t.business_name ILIKE @SearchPattern OR
                   g.grain_name ILIKE @SearchPattern)
            """;

        var countSql = $"""
            SELECT COUNT(*)::INT
            FROM inward_transaction i
            INNER JOIN trader_master t ON t.organization_id = i.organization_id AND t.trader_id = i.trader_id
            INNER JOIN grain_master g ON g.organization_id = i.organization_id AND g.grain_id = i.grain_id
            {whereClause};
            """;

        var listSql = $"""
            SELECT
                i.inward_id, i.organization_id, i.inward_no, i.inward_date,
                i.warehouse_id, w.warehouse_name,
                i.trader_id, t.business_name AS trader_name,
                i.grain_id, g.grain_name,
                i.unit_id, u.unit_code,
                i.vehicle_no, i.vehicle_type, i.driver_name, i.driver_mobile,
                i.challan_no, i.challan_date, i.mandi_receipt_no,
                i.declared_bags, i.declared_weight,
                COALESCE(wsum.gross_weight, 0.000) AS gross_weight,
                COALESCE(wsum.tare_weight, 0.000) AS tare_weight,
                i.actual_bags, i.actual_net_weight,
                i.gate_in_time, i.gate_out_time, i.remarks,
                i.inward_status, i.approval_status, i.is_cancelled, i.cancellation_reason,
                (i.is_cancelled = FALSE AND i.inward_status IN ('WEIGHED', 'QUALITY_CHECKED') AND
                    (i.actual_net_weight - COALESCE(lsum.lotted_weight, 0)) > 0) AS ready_for_lot_creation,
                COALESCE(wsum.weighment_count, 0)::INT AS weighment_count,
                COALESCE(lsum.lot_count, 0)::INT AS lot_count,
                COALESCE(lsum.lotted_weight, 0.000) AS lotted_weight,
                GREATEST(i.actual_net_weight - COALESCE(lsum.lotted_weight, 0.000), 0.000) AS remaining_weight_for_lots,
                i.created_on, i.modified_on
            FROM inward_transaction i
            INNER JOIN warehouse_master w ON w.organization_id = i.organization_id AND w.warehouse_id = i.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = i.organization_id AND t.trader_id = i.trader_id
            INNER JOIN grain_master g ON g.organization_id = i.organization_id AND g.grain_id = i.grain_id
            INNER JOIN unit_master u ON u.organization_id = i.organization_id AND u.unit_id = i.unit_id
            LEFT JOIN LATERAL (
                SELECT
                    MAX(gross_weight) AS gross_weight,
                    MAX(tare_weight) AS tare_weight,
                    COUNT(*)::INT AS weighment_count
                FROM inward_weighment iw
                WHERE iw.organization_id = i.organization_id
                  AND iw.inward_id = i.inward_id
                  AND iw.is_cancelled = FALSE
            ) wsum ON TRUE
            LEFT JOIN LATERAL (
                SELECT
                    COUNT(*)::INT AS lot_count,
                    COALESCE(SUM(initial_weight), 0.000) AS lotted_weight
                FROM lot_master lm
                WHERE lm.organization_id = i.organization_id
                  AND lm.inward_id = i.inward_id
                  AND lm.is_cancelled = FALSE
            ) lsum ON TRUE
            {whereClause}
            ORDER BY i.inward_date DESC, i.inward_id DESC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new
        {
            OrgId = orgId,
            filter.TraderId,
            filter.WarehouseId,
            filter.FromDate,
            filter.ToDate,
            Status = status,
            VehiclePattern = vehiclePattern,
            SearchPattern = searchPattern,
            PageSize = pageSize,
            Offset = offset
        };

        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<InwardDto>(listSql, param, cancellationToken: ct);
        return PagedResult<InwardDto>.Create(items, total, page, pageSize);
    }

    public Task<IReadOnlyList<InwardDto>> GetReadyForLotsAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                i.inward_id, i.organization_id, i.inward_no, i.inward_date,
                i.warehouse_id, w.warehouse_name,
                i.trader_id, t.business_name AS trader_name,
                i.grain_id, g.grain_name,
                i.unit_id, u.unit_code,
                i.vehicle_no, i.driver_name, i.driver_mobile,
                i.declared_bags, i.declared_weight, i.actual_bags, i.actual_net_weight,
                i.inward_status, i.approval_status, i.is_cancelled,
                TRUE AS ready_for_lot_creation,
                COALESCE(lsum.lot_count, 0)::INT AS lot_count,
                COALESCE(lsum.lotted_weight, 0.000) AS lotted_weight,
                (i.actual_net_weight - COALESCE(lsum.lotted_weight, 0.000)) AS remaining_weight_for_lots,
                i.created_on
            FROM inward_transaction i
            INNER JOIN warehouse_master w ON w.organization_id = i.organization_id AND w.warehouse_id = i.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = i.organization_id AND t.trader_id = i.trader_id
            INNER JOIN grain_master g ON g.organization_id = i.organization_id AND g.grain_id = i.grain_id
            INNER JOIN unit_master u ON u.organization_id = i.organization_id AND u.unit_id = i.unit_id
            LEFT JOIN LATERAL (
                SELECT COUNT(*)::INT AS lot_count, COALESCE(SUM(initial_weight), 0.000) AS lotted_weight
                FROM lot_master lm
                WHERE lm.organization_id = i.organization_id
                  AND lm.inward_id = i.inward_id
                  AND lm.is_cancelled = FALSE
            ) lsum ON TRUE
            WHERE i.organization_id = @OrgId
              AND i.is_cancelled = FALSE
              AND i.inward_status IN ('WEIGHED', 'QUALITY_CHECKED')
              AND (i.actual_net_weight - COALESCE(lsum.lotted_weight, 0.000)) > 0
            ORDER BY i.inward_date ASC, i.inward_id ASC;
            """;

        return _dbHelper.QueryAsync<InwardDto>(sql, new { OrgId = _tenant.OrganizationId }, cancellationToken: ct);
    }

    public async Task<InwardDto> GetByIdAsync(long inwardId, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;

        const string headerSql = """
            SELECT
                i.inward_id, i.organization_id, i.inward_no, i.inward_date,
                i.warehouse_id, w.warehouse_name,
                i.trader_id, t.business_name AS trader_name,
                i.grain_id, g.grain_name,
                i.unit_id, u.unit_code,
                i.vehicle_no, i.vehicle_type, i.driver_name, i.driver_mobile,
                i.challan_no, i.challan_date, i.mandi_receipt_no,
                i.declared_bags, i.declared_weight,
                COALESCE(wsum.gross_weight, 0.000) AS gross_weight,
                COALESCE(wsum.tare_weight, 0.000) AS tare_weight,
                i.actual_bags, i.actual_net_weight,
                i.gate_in_time, i.gate_out_time, i.remarks,
                i.inward_status, i.approval_status, i.is_cancelled, i.cancellation_reason,
                (i.is_cancelled = FALSE AND i.inward_status IN ('WEIGHED', 'QUALITY_CHECKED') AND
                    (i.actual_net_weight - COALESCE(lsum.lotted_weight, 0)) > 0) AS ready_for_lot_creation,
                COALESCE(wsum.weighment_count, 0)::INT AS weighment_count,
                COALESCE(lsum.lot_count, 0)::INT AS lot_count,
                COALESCE(lsum.lotted_weight, 0.000) AS lotted_weight,
                GREATEST(i.actual_net_weight - COALESCE(lsum.lotted_weight, 0.000), 0.000) AS remaining_weight_for_lots,
                i.created_on, i.modified_on
            FROM inward_transaction i
            INNER JOIN warehouse_master w ON w.organization_id = i.organization_id AND w.warehouse_id = i.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = i.organization_id AND t.trader_id = i.trader_id
            INNER JOIN grain_master g ON g.organization_id = i.organization_id AND g.grain_id = i.grain_id
            INNER JOIN unit_master u ON u.organization_id = i.organization_id AND u.unit_id = i.unit_id
            LEFT JOIN LATERAL (
                SELECT MAX(gross_weight) AS gross_weight, MAX(tare_weight) AS tare_weight, COUNT(*)::INT AS weighment_count
                FROM inward_weighment iw
                WHERE iw.organization_id = i.organization_id AND iw.inward_id = i.inward_id AND iw.is_cancelled = FALSE
            ) wsum ON TRUE
            LEFT JOIN LATERAL (
                SELECT COUNT(*)::INT AS lot_count, COALESCE(SUM(initial_weight), 0.000) AS lotted_weight
                FROM lot_master lm
                WHERE lm.organization_id = i.organization_id AND lm.inward_id = i.inward_id AND lm.is_cancelled = FALSE
            ) lsum ON TRUE
            WHERE i.organization_id = @OrgId AND i.inward_id = @InwardId;
            """;

        var header = await _dbHelper.QueryFirstOrDefaultAsync<InwardDto>(
            headerSql, new { OrgId = orgId, InwardId = inwardId }, cancellationToken: ct)
            ?? throw new NotFoundException("Inward entry not found in your organization.");

        const string weighmentsSql = """
            SELECT
                iw.weighment_id, iw.slip_no, iw.inward_id, iw.weighment_stage,
                iw.weighbridge_name, iw.weighbridge_ticket_no,
                iw.gross_weight, iw.tare_weight, iw.bag_count,
                iw.gunny_tare_weight, iw.moisture_deduction_weight, iw.other_deduction_weight,
                iw.net_weight, iw.unit_id, u.unit_code, iw.weighed_on, iw.remarks, iw.is_cancelled
            FROM inward_weighment iw
            INNER JOIN unit_master u ON u.organization_id = iw.organization_id AND u.unit_id = iw.unit_id
            WHERE iw.organization_id = @OrgId AND iw.inward_id = @InwardId
            ORDER BY iw.weighment_id ASC;
            """;

        var weighments = await _dbHelper.QueryAsync<InwardWeighmentDto>(
            weighmentsSql, new { OrgId = orgId, InwardId = inwardId }, cancellationToken: ct);

        return new InwardDto
        {
            InwardId = header.InwardId,
            OrganizationId = header.OrganizationId,
            InwardNo = header.InwardNo,
            InwardDate = header.InwardDate,
            WarehouseId = header.WarehouseId,
            WarehouseName = header.WarehouseName,
            TraderId = header.TraderId,
            TraderName = header.TraderName,
            GrainId = header.GrainId,
            GrainName = header.GrainName,
            UnitId = header.UnitId,
            UnitCode = header.UnitCode,
            VehicleNo = header.VehicleNo,
            VehicleType = header.VehicleType,
            DriverName = header.DriverName,
            DriverMobile = header.DriverMobile,
            ChallanNo = header.ChallanNo,
            ChallanDate = header.ChallanDate,
            MandiReceiptNo = header.MandiReceiptNo,
            DeclaredBags = header.DeclaredBags,
            DeclaredWeight = header.DeclaredWeight,
            GrossWeight = header.GrossWeight,
            TareWeight = header.TareWeight,
            ActualBags = header.ActualBags,
            ActualNetWeight = header.ActualNetWeight,
            GateInTime = header.GateInTime,
            GateOutTime = header.GateOutTime,
            Remarks = header.Remarks,
            InwardStatus = header.InwardStatus,
            ApprovalStatus = header.ApprovalStatus,
            IsCancelled = header.IsCancelled,
            CancellationReason = header.CancellationReason,
            ReadyForLotCreation = header.ReadyForLotCreation,
            WeighmentCount = weighments.Count,
            LotCount = header.LotCount,
            LottedWeight = header.LottedWeight,
            RemainingWeightForLots = header.RemainingWeightForLots,
            CreatedOn = header.CreatedOn,
            ModifiedOn = header.ModifiedOn,
            Weighments = weighments
        };
    }

    public async Task<InwardDto> CreateAsync(SaveInwardRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;
        var (netWeight, actualBags, weighments) = ValidateAndNormalizeWeighments(request);

        var inwardId = await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            await EnsureMastersExistAsync(orgId, request, tx, ct);

            var inwardNo = await GenerateInwardNoAsync(orgId, request.InwardDate.Year, tx, ct);
            var inwardStatus = request.Submit ? "WEIGHED" : "DRAFT";
            var approvalStatus = request.Submit ? "PENDING" : "DRAFT";

            const string insertHeaderSql = """
                INSERT INTO inward_transaction (
                    organization_id, inward_no, inward_date, warehouse_id, trader_id, grain_id, unit_id,
                    vehicle_no, vehicle_type, driver_name, driver_mobile, challan_no, challan_date,
                    mandi_receipt_no, declared_bags, declared_weight, actual_bags, actual_net_weight,
                    gate_in_time, remarks, idempotency_key, inward_status, approval_status, created_by
                )
                VALUES (
                    @OrgId, @InwardNo, @InwardDate, @WarehouseId, @TraderId, @GrainId, @UnitId,
                    @VehicleNo, @VehicleType, @DriverName, @DriverMobile, @ChallanNo, @ChallanDate,
                    @MandiReceiptNo, @DeclaredBags, @DeclaredWeight, @ActualBags, @ActualNetWeight,
                    @GateInTime, @Remarks, @IdempotencyKey, @InwardStatus, @ApprovalStatus, @UserId
                )
                RETURNING inward_id;
                """;

            var newInwardId = await _dbHelper.ExecuteScalarAsync<long>(insertHeaderSql, new
            {
                OrgId = orgId,
                InwardNo = inwardNo,
                request.InwardDate,
                request.WarehouseId,
                request.TraderId,
                request.GrainId,
                request.UnitId,
                VehicleNo = request.VehicleNo.Trim().ToUpperInvariant(),
                VehicleType = request.VehicleType?.Trim(),
                DriverName = request.DriverName?.Trim(),
                DriverMobile = request.DriverMobile?.Trim(),
                ChallanNo = request.ChallanNo?.Trim(),
                request.ChallanDate,
                MandiReceiptNo = request.MandiReceiptNo?.Trim(),
                request.DeclaredBags,
                request.DeclaredWeight,
                ActualBags = actualBags,
                ActualNetWeight = netWeight,
                GateInTime = request.GateInTime ?? DateTimeOffset.UtcNow,
                Remarks = request.Remarks?.Trim(),
                IdempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim(),
                InwardStatus = inwardStatus,
                ApprovalStatus = approvalStatus,
                UserId = userId
            }, tx, cancellationToken: ct);

            var seq = 1;
            foreach (var w in weighments)
            {
                await InsertWeighmentRowAsync(orgId, newInwardId, inwardNo, seq++, request.UnitId, w, userId, tx, ct);
            }

            return newInwardId;
        }, cancellationToken: ct);

        return await GetByIdAsync(inwardId, ct);
    }

    public async Task<InwardDto> UpdateAsync(long inwardId, SaveInwardRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;
        var (netWeight, actualBags, weighments) = ValidateAndNormalizeWeighments(request);

        await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            const string statusSql = """
                SELECT inward_status, inward_no, is_cancelled
                FROM inward_transaction
                WHERE organization_id = @OrgId AND inward_id = @InwardId
                FOR UPDATE;
                """;

            var row = await _dbHelper.QueryFirstOrDefaultAsync<(string InwardStatus, string InwardNo, bool IsCancelled)?>(
                statusSql, new { OrgId = orgId, InwardId = inwardId }, tx, cancellationToken: ct)
                ?? throw new NotFoundException("Inward entry not found in your organization.");

            if (row.IsCancelled) throw new AppException("Cancelled inward entries cannot be modified.");
            if (row.InwardStatus != "DRAFT") throw new AppException("Only DRAFT inward entries can be edited.");

            await EnsureMastersExistAsync(orgId, request, tx, ct);

            var nextStatus = request.Submit ? "WEIGHED" : "DRAFT";
            var nextApproval = request.Submit ? "PENDING" : "DRAFT";

            const string updateHeaderSql = """
                UPDATE inward_transaction
                SET inward_date = @InwardDate,
                    warehouse_id = @WarehouseId,
                    trader_id = @TraderId,
                    grain_id = @GrainId,
                    unit_id = @UnitId,
                    vehicle_no = @VehicleNo,
                    vehicle_type = @VehicleType,
                    driver_name = @DriverName,
                    driver_mobile = @DriverMobile,
                    challan_no = @ChallanNo,
                    challan_date = @ChallanDate,
                    mandi_receipt_no = @MandiReceiptNo,
                    declared_bags = @DeclaredBags,
                    declared_weight = @DeclaredWeight,
                    actual_bags = @ActualBags,
                    actual_net_weight = @ActualNetWeight,
                    gate_in_time = COALESCE(@GateInTime, gate_in_time),
                    remarks = @Remarks,
                    inward_status = @InwardStatus,
                    approval_status = @ApprovalStatus,
                    modified_by = @UserId
                WHERE organization_id = @OrgId AND inward_id = @InwardId;
                """;

            await _dbHelper.ExecuteAsync(updateHeaderSql, new
            {
                request.InwardDate,
                request.WarehouseId,
                request.TraderId,
                request.GrainId,
                request.UnitId,
                VehicleNo = request.VehicleNo.Trim().ToUpperInvariant(),
                VehicleType = request.VehicleType?.Trim(),
                DriverName = request.DriverName?.Trim(),
                DriverMobile = request.DriverMobile?.Trim(),
                ChallanNo = request.ChallanNo?.Trim(),
                request.ChallanDate,
                MandiReceiptNo = request.MandiReceiptNo?.Trim(),
                request.DeclaredBags,
                request.DeclaredWeight,
                ActualBags = actualBags,
                ActualNetWeight = netWeight,
                request.GateInTime,
                Remarks = request.Remarks?.Trim(),
                InwardStatus = nextStatus,
                ApprovalStatus = nextApproval,
                UserId = userId,
                OrgId = orgId,
                InwardId = inwardId
            }, tx, cancellationToken: ct);

            // Replace draft weighments cleanly
            await _dbHelper.ExecuteAsync(
                "DELETE FROM inward_weighment WHERE organization_id = @OrgId AND inward_id = @InwardId;",
                new { OrgId = orgId, InwardId = inwardId }, tx, cancellationToken: ct);

            var seq = 1;
            foreach (var w in weighments)
            {
                await InsertWeighmentRowAsync(orgId, inwardId, row.InwardNo, seq++, request.UnitId, w, userId, tx, ct);
            }

            return true;
        }, cancellationToken: ct);

        return await GetByIdAsync(inwardId, ct);
    }

    public async Task<InwardDto> SubmitAsync(long inwardId, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            const string sql = """
                SELECT inward_status, actual_net_weight, is_cancelled
                FROM inward_transaction
                WHERE organization_id = @OrgId AND inward_id = @InwardId
                FOR UPDATE;
                """;

            var row = await _dbHelper.QueryFirstOrDefaultAsync<(string Status, decimal NetWeight, bool IsCancelled)?>(
                sql, new { OrgId = orgId, InwardId = inwardId }, tx, cancellationToken: ct)
                ?? throw new NotFoundException("Inward entry not found in your organization.");

            if (row.IsCancelled) throw new AppException("Cannot submit a cancelled inward entry.");
            if (row.Status != "DRAFT") throw new AppException("Inward entry is already submitted.");
            if (row.NetWeight <= 0) throw new AppException("Net weight must be greater than zero before submitting.");

            await _dbHelper.ExecuteAsync("""
                UPDATE inward_transaction
                SET inward_status = 'WEIGHED',
                    approval_status = 'PENDING',
                    modified_by = @UserId
                WHERE organization_id = @OrgId AND inward_id = @InwardId;
                """, new { UserId = userId, OrgId = orgId, InwardId = inwardId }, tx, cancellationToken: ct);
            return true;
        }, cancellationToken: ct);

        return await GetByIdAsync(inwardId, ct);
    }

    public async Task<InwardWeighmentDto> AddWeighmentAsync(
        long inwardId, SaveInwardWeighmentRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;
        ValidateSingleWeighment(request);

        var newId = await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            const string fetchSql = """
                SELECT inward_no, unit_id, inward_status, is_cancelled
                FROM inward_transaction
                WHERE organization_id = @OrgId AND inward_id = @InwardId
                FOR UPDATE;
                """;
            var header = await _dbHelper.QueryFirstOrDefaultAsync<(string InwardNo, long UnitId, string InwardStatus, bool IsCancelled)?>(
                fetchSql, new { OrgId = orgId, InwardId = inwardId }, tx, cancellationToken: ct)
                ?? throw new NotFoundException("Inward entry not found in your organization.");

            if (header.IsCancelled) throw new AppException("Cannot add weighment to a cancelled inward entry.");
            if (header.InwardStatus is "LOT_CREATED" or "COMPLETED")
            {
                throw new AppException("Cannot modify weighments after lots have been completely created for this inward.");
            }

            if (request.WeighmentStage is "NET_FINAL" or "REWEIGH")
            {
                var lottedWeight = await _dbHelper.ExecuteScalarAsync<decimal>(
                    "SELECT COALESCE(SUM(initial_weight), 0) FROM lot_master WHERE organization_id = @OrgId AND inward_id = @InwardId AND is_cancelled = FALSE;",
                    new { OrgId = orgId, InwardId = inwardId }, tx, cancellationToken: ct);
                var newNet = CalculateNetWeight(request);
                if (newNet < lottedWeight)
                {
                    throw new AppException($"Reweigh net weight ({newNet:0.000}) cannot be less than already-lotted weight ({lottedWeight:0.000}).");
                }
            }

            var nextSeq = await _dbHelper.ExecuteScalarAsync<int>(
                "SELECT COALESCE(COUNT(*), 0)::INT + 1 FROM inward_weighment WHERE organization_id = @OrgId AND inward_id = @InwardId;",
                new { OrgId = orgId, InwardId = inwardId }, tx, cancellationToken: ct);

            var id = await InsertWeighmentRowAsync(orgId, inwardId, header.InwardNo, nextSeq, header.UnitId, request, userId, tx, ct);

            // If a NET_FINAL or REWEIGH slip adds weight, refresh header actual totals
            if (request.WeighmentStage is "NET_FINAL" or "REWEIGH")
            {
                var calculatedNet = CalculateNetWeight(request);
                await _dbHelper.ExecuteAsync("""
                    UPDATE inward_transaction
                    SET actual_net_weight = @NetWeight,
                        actual_bags = CASE WHEN @BagCount > 0 THEN @BagCount ELSE actual_bags END,
                        modified_by = @UserId
                    WHERE organization_id = @OrgId AND inward_id = @InwardId;
                    """,
                    new { NetWeight = calculatedNet, request.BagCount, UserId = userId, OrgId = orgId, InwardId = inwardId },
                    tx, cancellationToken: ct);
            }

            return id;
        }, cancellationToken: ct);

        const string selectSql = """
            SELECT iw.weighment_id, iw.slip_no, iw.inward_id, iw.weighment_stage,
                   iw.weighbridge_name, iw.weighbridge_ticket_no,
                   iw.gross_weight, iw.tare_weight, iw.bag_count,
                   iw.gunny_tare_weight, iw.moisture_deduction_weight, iw.other_deduction_weight,
                   iw.net_weight, iw.unit_id, u.unit_code, iw.weighed_on, iw.remarks, iw.is_cancelled
            FROM inward_weighment iw
            INNER JOIN unit_master u ON u.organization_id = iw.organization_id AND u.unit_id = iw.unit_id
            WHERE iw.organization_id = @OrgId AND iw.weighment_id = @Id;
            """;

        return await _dbHelper.QueryFirstOrDefaultAsync<InwardWeighmentDto>(
            selectSql, new { OrgId = orgId, Id = newId }, cancellationToken: ct)
            ?? throw new NotFoundException("Weighment record not found.");
    }

    public async Task<InwardDto> CancelAsync(long inwardId, CancelInwardRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var exists = await _dbHelper.ExecuteScalarAsync<long?>(
                "SELECT inward_id FROM inward_transaction WHERE organization_id = @OrgId AND inward_id = @InwardId FOR UPDATE;",
                new { OrgId = orgId, InwardId = inwardId }, tx, cancellationToken: ct);
            if (exists is null)
            {
                throw new NotFoundException("Inward entry not found in your organization.");
            }

            var lotCount = await _dbHelper.ExecuteScalarAsync<int>(
                "SELECT COUNT(*)::INT FROM lot_master WHERE organization_id = @OrgId AND inward_id = @InwardId AND is_cancelled = FALSE;",
                new { OrgId = orgId, InwardId = inwardId }, tx, cancellationToken: ct);

            if (lotCount > 0)
            {
                throw new AppException("Cannot cancel an inward entry after lots have been created. Cancel the lots first.");
            }

            var affected = await _dbHelper.ExecuteAsync("""
                UPDATE inward_transaction
                SET inward_status = 'CANCELLED',
                    is_cancelled = TRUE,
                    cancelled_by = @UserId,
                    cancelled_on = NOW(),
                    cancellation_reason = @Reason,
                    modified_by = @UserId
                WHERE organization_id = @OrgId AND inward_id = @InwardId AND is_cancelled = FALSE;
                """,
                new { UserId = userId, Reason = request.Reason.Trim(), OrgId = orgId, InwardId = inwardId },
                tx, cancellationToken: ct);

            if (affected == 0)
            {
                throw new NotFoundException("Active inward entry not found in your organization.");
            }

            return true;
        }, cancellationToken: ct);

        return await GetByIdAsync(inwardId, ct);
    }

    private static (decimal NetWeight, int ActualBags, IReadOnlyList<SaveInwardWeighmentRequestDto> Weighments)
        ValidateAndNormalizeWeighments(SaveInwardRequestDto request)
    {
        if (request.GrossWeight < 0 || request.TareWeight < 0 || request.DeclaredWeight < 0)
        {
            throw new AppException("Weights cannot be negative.");
        }

        if (request.BagCount < 0 || request.DeclaredBags < 0)
        {
            throw new AppException("Bag counts cannot be negative.");
        }

        if (request.Weighments is { Count: > 0 })
        {
            decimal totalNet = 0m;
            int totalBags = 0;
            foreach (var w in request.Weighments)
            {
                ValidateSingleWeighment(w);
                if (w.WeighmentStage is "NET_FINAL" or "REWEIGH")
                {
                    totalNet += CalculateNetWeight(w);
                    totalBags += w.BagCount;
                }
            }

            // If user entered only GROSS & TARE slips separately without NET_FINAL, calculate from header/slips
            if (totalNet <= 0)
            {
                var gross = request.GrossWeight > 0 ? request.GrossWeight : request.Weighments.Max(x => x.GrossWeight);
                var tare = request.TareWeight > 0 ? request.TareWeight : request.Weighments.Max(x => x.TareWeight);
                if (tare > gross)
                {
                    throw new AppException("Tare weight cannot exceed gross weight.");
                }
                totalNet = Math.Round(gross - tare, 3);
                totalBags = request.BagCount > 0 ? request.BagCount : request.Weighments.Max(x => x.BagCount);
            }

            if (request.Submit && totalNet <= 0)
            {
                throw new AppException("Net weight must be greater than zero when submitting an inward entry.");
            }

            return (totalNet, totalBags, request.Weighments);
        }

        if (request.TareWeight > request.GrossWeight)
        {
            throw new AppException("Tare weight cannot exceed gross weight (Net Weight cannot be negative).");
        }

        var headerNet = Math.Round(request.GrossWeight - request.TareWeight, 3);
        if (request.Submit && headerNet <= 0)
        {
            throw new AppException("Net weight must be greater than zero when submitting an inward entry.");
        }

        var defaultList = new List<SaveInwardWeighmentRequestDto>
        {
            new()
            {
                WeighmentStage = "NET_FINAL",
                GrossWeight = request.GrossWeight,
                TareWeight = request.TareWeight,
                BagCount = request.BagCount,
                Remarks = "Primary inward weighment"
            }
        };

        return (headerNet, request.BagCount, defaultList);
    }

    private static void ValidateSingleWeighment(SaveInwardWeighmentRequestDto w)
    {
        if (w.GrossWeight < 0 || w.TareWeight < 0 || w.GunnyTareWeight < 0 ||
            w.MoistureDeductionWeight < 0 || w.OtherDeductionWeight < 0)
        {
            throw new AppException("Weighment weights and deductions cannot be negative.");
        }

        if (w.BagCount < 0)
        {
            throw new AppException("Bag count cannot be negative.");
        }

        if (w.WeighmentStage is "NET_FINAL" or "REWEIGH")
        {
            if (CalculateNetWeight(w) < 0)
            {
                throw new AppException($"Tare and deductions cannot exceed gross weight for {w.WeighmentStage} weighment.");
            }
        }
    }

    private static decimal CalculateNetWeight(SaveInwardWeighmentRequestDto w)
        => Math.Round(w.GrossWeight - w.TareWeight - w.GunnyTareWeight - w.MoistureDeductionWeight - w.OtherDeductionWeight, 3);

    private async Task<long> InsertWeighmentRowAsync(
        long orgId,
        long inwardId,
        string inwardNo,
        int seq,
        long unitId,
        SaveInwardWeighmentRequestDto w,
        long userId,
        IDbTransaction tx,
        CancellationToken ct)
    {
        var netWeight = w.WeighmentStage is "GROSS" or "TARE" ? 0.000m : CalculateNetWeight(w);
        var slipNo = $"{inwardNo}-W{seq:D2}";

        const string sql = """
            INSERT INTO inward_weighment (
                organization_id, slip_no, inward_id, weighment_stage,
                weighbridge_name, weighbridge_ticket_no,
                gross_weight, tare_weight, bag_count,
                gunny_tare_weight, moisture_deduction_weight, other_deduction_weight,
                net_weight, unit_id, weighed_by, weighed_on, remarks,
                approval_status, created_by
            )
            VALUES (
                @OrgId, @SlipNo, @InwardId, @Stage,
                @WeighbridgeName, @TicketNo,
                @GrossWeight, @TareWeight, @BagCount,
                @GunnyTareWeight, @MoistureDeductionWeight, @OtherDeductionWeight,
                @NetWeight, @UnitId, @UserId, NOW(), @Remarks,
                'APPROVED', @UserId
            )
            RETURNING weighment_id;
            """;

        return await _dbHelper.ExecuteScalarAsync<long>(sql, new
        {
            OrgId = orgId,
            SlipNo = slipNo,
            InwardId = inwardId,
            Stage = w.WeighmentStage,
            WeighbridgeName = w.WeighbridgeName?.Trim(),
            TicketNo = w.WeighbridgeTicketNo?.Trim(),
            w.GrossWeight,
            w.TareWeight,
            w.BagCount,
            w.GunnyTareWeight,
            w.MoistureDeductionWeight,
            w.OtherDeductionWeight,
            NetWeight = netWeight,
            UnitId = unitId,
            UserId = userId,
            Remarks = w.Remarks?.Trim()
        }, tx, cancellationToken: ct);
    }

    private async Task<string> GenerateInwardNoAsync(long orgId, int year, IDbTransaction tx, CancellationToken ct)
    {
        // Transaction-scoped advisory lock prevents duplicate inward numbers under concurrent saves
        await _dbHelper.ExecuteAsync(
            "SELECT pg_advisory_xact_lock(@LockKey);",
            new { LockKey = (orgId * 10000L) + year },
            tx,
            cancellationToken: ct);

        var prefix = $"INW-{year}-";
        const string sql = """
            SELECT COALESCE(MAX(CAST(SPLIT_PART(inward_no, '-', 3) AS INT)), 0) + 1
            FROM inward_transaction
            WHERE organization_id = @OrgId
              AND inward_no LIKE @Prefix
              AND SPLIT_PART(inward_no, '-', 3) ~ '^[0-9]+$';
            """;

        var nextSeq = await _dbHelper.ExecuteScalarAsync<int>(
            sql, new { OrgId = orgId, Prefix = $"{prefix}%" }, tx, cancellationToken: ct);

        return $"{prefix}{nextSeq:D4}";
    }

    private async Task EnsureMastersExistAsync(long orgId, SaveInwardRequestDto req, IDbTransaction tx, CancellationToken ct)
    {
        if (!await _dbHelper.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM trader_master WHERE organization_id = @OrgId AND trader_id = @Id AND is_active = TRUE);",
            new { OrgId = orgId, Id = req.TraderId }, tx, cancellationToken: ct))
        {
            throw new AppException("Selected trader does not exist or is inactive.");
        }

        if (!await _dbHelper.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM warehouse_master WHERE organization_id = @OrgId AND warehouse_id = @Id AND is_active = TRUE);",
            new { OrgId = orgId, Id = req.WarehouseId }, tx, cancellationToken: ct))
        {
            throw new AppException("Selected warehouse does not exist or is inactive.");
        }

        if (!await _dbHelper.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM grain_master WHERE organization_id = @OrgId AND grain_id = @Id AND is_active = TRUE);",
            new { OrgId = orgId, Id = req.GrainId }, tx, cancellationToken: ct))
        {
            throw new AppException("Selected grain commodity does not exist or is inactive.");
        }

        if (!await _dbHelper.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM unit_master WHERE organization_id = @OrgId AND unit_id = @Id AND is_active = TRUE);",
            new { OrgId = orgId, Id = req.UnitId }, tx, cancellationToken: ct))
        {
            throw new AppException("Selected unit does not exist or is inactive.");
        }
    }
}
