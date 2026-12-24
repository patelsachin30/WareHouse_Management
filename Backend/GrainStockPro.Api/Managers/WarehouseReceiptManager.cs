using System.Data;
using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using GrainStockPro.Api.Reports;

namespace GrainStockPro.Api.Managers;

public sealed class WarehouseReceiptManager : IWarehouseReceiptManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;
    private readonly IConfiguration _configuration;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public WarehouseReceiptManager(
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

    public async Task<PagedResult<WarehouseReceiptDto>> GetPagedAsync(ReceiptFilterDto filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var orgId = _tenant.OrganizationId;
        var searchPattern = string.IsNullOrWhiteSpace(filter.Search) ? null : $"%{filter.Search.Trim()}%";
        var status = string.IsNullOrWhiteSpace(filter.Status) ? null : filter.Status.Trim().ToUpperInvariant();
        var approval = string.IsNullOrWhiteSpace(filter.ApprovalStatus) ? null : filter.ApprovalStatus.Trim().ToUpperInvariant();

        const string whereSql = """
            WHERE wr.organization_id = @OrgId
              AND (@TraderId::BIGINT IS NULL OR wr.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR wr.warehouse_id = @WarehouseId)
              AND (@Status::TEXT IS NULL OR wr.receipt_status = @Status)
              AND (@ApprovalStatus::TEXT IS NULL OR wr.approval_status = @ApprovalStatus)
              AND (@FromDate::DATE IS NULL OR wr.receipt_date >= @FromDate)
              AND (@ToDate::DATE IS NULL OR wr.receipt_date <= @ToDate)
              AND (@SearchPattern::TEXT IS NULL OR
                   wr.receipt_no ILIKE @SearchPattern OR
                   t.business_name ILIKE @SearchPattern OR
                   t.mobile_no ILIKE @SearchPattern OR
                   EXISTS (
                       SELECT 1 FROM receipt_detail rd
                       INNER JOIN lot_master l ON l.organization_id = rd.organization_id AND l.lot_id = rd.lot_id
                       WHERE rd.organization_id = wr.organization_id
                         AND rd.receipt_id = wr.receipt_id
                         AND l.lot_no ILIKE @SearchPattern
                   ))
            """;

        var countSql = $"""
            SELECT COUNT(*)::INT
            FROM warehouse_receipt wr
            INNER JOIN trader_master t ON t.organization_id = wr.organization_id AND t.trader_id = wr.trader_id
            {whereSql};
            """;

        var listSql = $"""
            SELECT
                wr.receipt_id, wr.organization_id, o.organization_name, o.gstin AS organization_gstin,
                wr.receipt_no, wr.receipt_date, wr.receipt_type,
                wr.warehouse_id, w.warehouse_name,
                CONCAT_WS(', ', w.address_line1, w.city, w.state, w.pincode) AS warehouse_address,
                w.wdra_reg_no,
                wr.trader_id, t.business_name AS trader_name, t.mobile_no AS trader_mobile,
                wr.valid_from, wr.valid_until,
                wr.total_lots, wr.total_bags, wr.total_weight,
                ROUND(wr.total_weight * (u.base_factor_kg / 100.0), 3) AS total_quantity_quintals,
                wr.unit_id, u.unit_code,
                wr.declared_value, wr.insured_value, wr.insurance_policy_no,
                wr.pledge_status, wr.pledged_bank_name, wr.remarks,
                wr.receipt_status, wr.approval_status, wr.is_cancelled,
                wr.cancellation_reason, wr.cancelled_on,
                (SELECT STRING_AGG(l.lot_no, ', ' ORDER BY l.lot_no)
                 FROM receipt_detail rd
                 INNER JOIN lot_master l ON l.organization_id = rd.organization_id AND l.lot_id = rd.lot_id
                 WHERE rd.organization_id = wr.organization_id AND rd.receipt_id = wr.receipt_id) AS lot_summary,
                wr.created_on
            FROM warehouse_receipt wr
            INNER JOIN organization_master o ON o.organization_id = wr.organization_id
            INNER JOIN warehouse_master w ON w.organization_id = wr.organization_id AND w.warehouse_id = wr.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = wr.organization_id AND t.trader_id = wr.trader_id
            INNER JOIN unit_master u ON u.organization_id = wr.organization_id AND u.unit_id = wr.unit_id
            {whereSql}
            ORDER BY wr.receipt_date DESC, wr.receipt_id DESC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new
        {
            OrgId = orgId,
            filter.TraderId,
            filter.WarehouseId,
            Status = status,
            ApprovalStatus = approval,
            filter.FromDate,
            filter.ToDate,
            SearchPattern = searchPattern,
            PageSize = pageSize,
            Offset = offset
        };

        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<WarehouseReceiptDto>(listSql, param, cancellationToken: ct);
        return PagedResult<WarehouseReceiptDto>.Create(items, total, page, pageSize);
    }

    public Task<IReadOnlyList<EligibleLotForReceiptDto>> GetEligibleLotsAsync(
        long? traderId, long? warehouseId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                l.lot_id, l.lot_no,
                l.trader_id, t.business_name AS trader_name,
                l.warehouse_id, w.warehouse_name,
                g.grain_name, l.grade_code, l.moisture_pct,
                l.available_bags, l.available_weight,
                ROUND(l.available_weight * (u.base_factor_kg / 100.0), 3) AS quantity_quintals,
                u.unit_code, l.monthly_storage_rate, l.declared_rate_per_unit,
                (SELECT STRING_AGG(gd.godown_code || '/' || sm.stack_code, ', ')
                 FROM lot_allocation la
                 INNER JOIN godown_master gd ON gd.organization_id = la.organization_id AND gd.godown_id = la.godown_id
                 INNER JOIN stack_master sm ON sm.organization_id = la.organization_id AND sm.stack_id = la.stack_id
                 WHERE la.organization_id = l.organization_id AND la.lot_id = l.lot_id AND la.is_cancelled = FALSE) AS godown_and_stack
            FROM lot_master l
            INNER JOIN trader_master t ON t.organization_id = l.organization_id AND t.trader_id = l.trader_id
            INNER JOIN warehouse_master w ON w.organization_id = l.organization_id AND w.warehouse_id = l.warehouse_id
            INNER JOIN grain_master g ON g.organization_id = l.organization_id AND g.grain_id = l.grain_id
            INNER JOIN unit_master u ON u.organization_id = l.organization_id AND u.unit_id = l.unit_id
            WHERE l.organization_id = @OrgId
              AND l.is_cancelled = FALSE
              AND l.available_weight > 0
              AND (@TraderId::BIGINT IS NULL OR l.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR l.warehouse_id = @WarehouseId)
              AND NOT EXISTS (
                  SELECT 1
                  FROM receipt_detail rd
                  INNER JOIN warehouse_receipt wr
                      ON wr.organization_id = rd.organization_id AND wr.receipt_id = rd.receipt_id
                  WHERE rd.organization_id = l.organization_id
                    AND rd.lot_id = l.lot_id
                    AND wr.is_cancelled = FALSE
              )
            ORDER BY l.deposit_date DESC, l.lot_no ASC;
            """;

        return _dbHelper.QueryAsync<EligibleLotForReceiptDto>(
            sql, new { OrgId = _tenant.OrganizationId, TraderId = traderId, WarehouseId = warehouseId }, cancellationToken: ct);
    }

    public async Task<WarehouseReceiptDto> GetByIdAsync(long receiptId, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;

        const string headerSql = """
            SELECT
                wr.receipt_id, wr.organization_id, o.organization_name, o.gstin AS organization_gstin,
                wr.receipt_no, wr.receipt_date, wr.receipt_type,
                wr.warehouse_id, w.warehouse_name,
                CONCAT_WS(', ', w.address_line1, w.city, w.state, w.pincode) AS warehouse_address,
                w.wdra_reg_no,
                wr.trader_id, t.business_name AS trader_name, t.mobile_no AS trader_mobile,
                wr.valid_from, wr.valid_until,
                wr.total_lots, wr.total_bags, wr.total_weight,
                ROUND(wr.total_weight * (u.base_factor_kg / 100.0), 3) AS total_quantity_quintals,
                wr.unit_id, u.unit_code,
                wr.declared_value, wr.insured_value, wr.insurance_policy_no,
                wr.pledge_status, wr.pledged_bank_name, wr.remarks,
                wr.receipt_status, wr.approval_status, wr.is_cancelled,
                wr.cancellation_reason, wr.cancelled_on, wr.created_on
            FROM warehouse_receipt wr
            INNER JOIN organization_master o ON o.organization_id = wr.organization_id
            INNER JOIN warehouse_master w ON w.organization_id = wr.organization_id AND w.warehouse_id = wr.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = wr.organization_id AND t.trader_id = wr.trader_id
            INNER JOIN unit_master u ON u.organization_id = wr.organization_id AND u.unit_id = wr.unit_id
            WHERE wr.organization_id = @OrgId AND wr.receipt_id = @ReceiptId;
            """;

        var header = await _dbHelper.QueryFirstOrDefaultAsync<WarehouseReceiptDto>(
            headerSql, new { OrgId = orgId, ReceiptId = receiptId }, cancellationToken: ct)
            ?? throw new NotFoundException("Warehouse receipt not found in your organization.");

        const string detailsSql = """
            SELECT
                rd.receipt_detail_id, rd.lot_id, l.lot_no,
                rd.grain_id, g.grain_name,
                rd.unit_id, u.unit_code, rd.grade_code,
                l.moisture_pct,
                qt.foreign_matter_pct, qt.damaged_grain_pct,
                (SELECT STRING_AGG(gd.godown_code || '/' || sm.stack_code, ', ')
                 FROM lot_allocation la
                 INNER JOIN godown_master gd ON gd.organization_id = la.organization_id AND gd.godown_id = la.godown_id
                 INNER JOIN stack_master sm ON sm.organization_id = la.organization_id AND sm.stack_id = la.stack_id
                 WHERE la.organization_id = rd.organization_id AND la.lot_id = rd.lot_id AND la.is_cancelled = FALSE) AS godown_and_stack,
                rd.receipt_bags, rd.receipt_weight,
                ROUND(rd.receipt_weight * (u.base_factor_kg / 100.0), 3) AS quantity_quintals,
                rd.released_bags, rd.released_weight,
                rd.storage_rate_per_unit, rd.assessed_value, rd.line_status
            FROM receipt_detail rd
            INNER JOIN lot_master l ON l.organization_id = rd.organization_id AND l.lot_id = rd.lot_id
            INNER JOIN grain_master g ON g.organization_id = rd.organization_id AND g.grain_id = rd.grain_id
            INNER JOIN unit_master u ON u.organization_id = rd.organization_id AND u.unit_id = rd.unit_id
            LEFT JOIN LATERAL (
                SELECT foreign_matter_pct, damaged_grain_pct
                FROM quality_test q
                WHERE q.organization_id = rd.organization_id
                  AND (q.lot_id = rd.lot_id OR (q.lot_id IS NULL AND q.inward_id = l.inward_id))
                  AND q.is_cancelled = FALSE
                ORDER BY q.tested_on DESC
                LIMIT 1
            ) qt ON TRUE
            WHERE rd.organization_id = @OrgId AND rd.receipt_id = @ReceiptId
            ORDER BY l.lot_no ASC;
            """;

        var details = await _dbHelper.QueryAsync<ReceiptDetailDto>(
            detailsSql, new { OrgId = orgId, ReceiptId = receiptId }, cancellationToken: ct);

        const string auditSql = """
            SELECT
                a.audit_id, a.action_type, a.previous_status, a.new_status,
                a.action_remarks, u.full_name AS performed_by_name, a.performed_on
            FROM warehouse_receipt_audit a
            LEFT JOIN user_master u ON u.user_id = a.performed_by
            WHERE a.organization_id = @OrgId AND a.receipt_id = @ReceiptId
            ORDER BY a.performed_on DESC, a.audit_id DESC;
            """;

        var audit = await _dbHelper.QueryAsync<ReceiptAuditDto>(
            auditSql, new { OrgId = orgId, ReceiptId = receiptId }, cancellationToken: ct);

        return new WarehouseReceiptDto
        {
            ReceiptId = header.ReceiptId,
            OrganizationId = header.OrganizationId,
            OrganizationName = header.OrganizationName,
            OrganizationGstin = header.OrganizationGstin,
            ReceiptNo = header.ReceiptNo,
            ReceiptDate = header.ReceiptDate,
            ReceiptType = header.ReceiptType,
            WarehouseId = header.WarehouseId,
            WarehouseName = header.WarehouseName,
            WarehouseAddress = header.WarehouseAddress,
            WdraRegNo = header.WdraRegNo,
            TraderId = header.TraderId,
            TraderName = header.TraderName,
            TraderMobile = header.TraderMobile,
            ValidFrom = header.ValidFrom,
            ValidUntil = header.ValidUntil,
            TotalLots = header.TotalLots,
            TotalBags = header.TotalBags,
            TotalWeight = header.TotalWeight,
            TotalQuantityQuintals = details.Sum(d => d.QuantityQuintals),
            UnitId = header.UnitId,
            UnitCode = header.UnitCode,
            DeclaredValue = header.DeclaredValue,
            InsuredValue = header.InsuredValue,
            InsurancePolicyNo = header.InsurancePolicyNo,
            PledgeStatus = header.PledgeStatus,
            PledgedBankName = header.PledgedBankName,
            Remarks = header.Remarks,
            ReceiptStatus = header.ReceiptStatus,
            ApprovalStatus = header.ApprovalStatus,
            IsCancelled = header.IsCancelled,
            CancellationReason = header.CancellationReason,
            CancelledOn = header.CancelledOn,
            CreatedOn = header.CreatedOn,
            Details = details,
            AuditHistory = audit
        };
    }

    public async Task<WarehouseReceiptDto> CreateAsync(CreateWarehouseReceiptRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        ReceiptValidationRules.ValidateNoDuplicateLots(request.Lots.Select(l => l.LotId).ToList());
        if (request.ValidUntil.HasValue && request.ValidUntil.Value < request.ReceiptDate)
        {
            throw new AppException("Receipt validity date cannot be earlier than the receipt date.");
        }

        var receiptId = await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var lockedLots = new List<(LotReceiptRow Lot, CreateReceiptLotItemDto Req)>();

            // Sort by LotId to prevent cross-request deadlocks on multi-lot receipts (M-6)
            foreach (var item in request.Lots.OrderBy(l => l.LotId))
            {
                const string lotSql = """
                    SELECT l.lot_id, l.lot_no, l.warehouse_id, l.trader_id, l.grain_id, l.unit_id, u.unit_code, l.grade_code,
                           l.available_bags, l.available_weight, l.monthly_storage_rate, l.declared_rate_per_unit,
                           l.lot_status, l.is_cancelled
                    FROM lot_master l
                    JOIN unit_master u ON u.organization_id = l.organization_id AND u.unit_id = l.unit_id
                    WHERE l.organization_id = @OrgId AND l.lot_id = @LotId
                    FOR UPDATE OF l;
                    """;

                var lot = await _dbHelper.QueryFirstOrDefaultAsync<LotReceiptRow>(
                    lotSql, new { OrgId = orgId, item.LotId }, tx, cancellationToken: ct)
                    ?? throw new NotFoundException($"Lot ID {item.LotId} not found in your organization.");

                if (lot.IsCancelled) throw new AppException($"Lot '{lot.LotNo}' is cancelled and cannot be included in a receipt.");
                if (string.Equals(lot.LotStatus, "ON_HOLD", StringComparison.OrdinalIgnoreCase))
                    throw new AppException($"Lot '{lot.LotNo}' is currently ON_HOLD and cannot be included in a receipt.");

                ReceiptValidationRules.ValidateLotQuantityMatchesReceipt(
                    lot.LotNo, lot.AvailableWeight, lot.AvailableBags, item.ExpectedWeight, item.ExpectedBags);

                var alreadyReceipted = await _dbHelper.ExecuteScalarAsync<bool>("""
                    SELECT EXISTS (
                        SELECT 1 FROM receipt_detail rd
                        INNER JOIN warehouse_receipt wr ON wr.organization_id = rd.organization_id AND wr.receipt_id = rd.receipt_id
                        WHERE rd.organization_id = @OrgId AND rd.lot_id = @LotId AND wr.is_cancelled = FALSE
                    );
                    """, new { OrgId = orgId, item.LotId }, tx, cancellationToken: ct);

                if (alreadyReceipted)
                {
                    throw new ConflictException($"Lot '{lot.LotNo}' is already covered under an active warehouse receipt.");
                }

                lockedLots.Add((lot, item));
            }

            var first = lockedLots[0].Lot;
            if (lockedLots.Any(x => x.Lot.TraderId != first.TraderId || x.Lot.WarehouseId != first.WarehouseId))
            {
                throw new AppException("All lots on a single warehouse receipt must belong to the same Trader and Warehouse.");
            }

            if (lockedLots.Any(x => x.Lot.UnitId != first.UnitId))
            {
                throw new AppException("All lots on a single warehouse receipt must share the same weight unit.");
            }

            var receiptNo = await GenerateReceiptNumberAsync(orgId, request.ReceiptDate.Year, tx, ct);
            var totalLots = lockedLots.Count;
            var totalBags = lockedLots.Sum(x => x.Lot.AvailableBags);
            var totalWeight = Math.Round(lockedLots.Sum(x => x.Lot.AvailableWeight), 3);
            var declaredValue = Math.Round(lockedLots.Sum(x => x.Lot.AvailableWeight * x.Lot.DeclaredRatePerUnit), 2);
            var insuredValue = request.InsuredValue > 0 ? request.InsuredValue : declaredValue;

            const string insertHeaderSql = """
                INSERT INTO warehouse_receipt (
                    organization_id, receipt_no, receipt_date, receipt_type,
                    warehouse_id, trader_id, valid_from, valid_until,
                    total_lots, total_bags, total_weight, unit_id,
                    declared_value, insured_value, insurance_policy_no,
                    pledge_status, remarks, idempotency_key,
                    receipt_status, approval_status, approved_by, approved_on, created_by
                )
                VALUES (
                    @OrgId, @ReceiptNo, @ReceiptDate, @ReceiptType,
                    @WarehouseId, @TraderId, @ValidFrom, @ValidUntil,
                    @TotalLots, @TotalBags, @TotalWeight, @UnitId,
                    @DeclaredValue, @InsuredValue, @InsurancePolicyNo,
                    'UNPLEDGED', @Remarks, @IdempotencyKey,
                    'ISSUED', 'APPROVED', @UserId, NOW(), @UserId
                )
                RETURNING receipt_id;
                """;

            var newReceiptId = await _dbHelper.ExecuteScalarAsync<long>(insertHeaderSql, new
            {
                OrgId = orgId,
                ReceiptNo = receiptNo,
                request.ReceiptDate,
                request.ReceiptType,
                first.WarehouseId,
                first.TraderId,
                ValidFrom = request.ReceiptDate,
                request.ValidUntil,
                TotalLots = totalLots,
                TotalBags = totalBags,
                TotalWeight = totalWeight,
                first.UnitId,
                DeclaredValue = declaredValue,
                InsuredValue = insuredValue,
                InsurancePolicyNo = request.InsurancePolicyNo?.Trim(),
                Remarks = request.Remarks?.Trim(),
                IdempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim(),
                UserId = userId
            }, tx, cancellationToken: ct);

            const string insertDetailSql = """
                INSERT INTO receipt_detail (
                    organization_id, receipt_id, lot_id, grain_id, unit_id, grade_code,
                    receipt_bags, receipt_weight, released_bags, released_weight,
                    storage_rate_per_unit, assessed_value, line_status, created_by
                )
                VALUES (
                    @OrgId, @ReceiptId, @LotId, @GrainId, @UnitId, @GradeCode,
                    @Bags, @Weight, 0, 0.000,
                    @StorageRate, @AssessedValue, 'ACTIVE', @UserId
                );
                """;

            foreach (var (lot, _) in lockedLots)
            {
                await _dbHelper.ExecuteAsync(insertDetailSql, new
                {
                    OrgId = orgId,
                    ReceiptId = newReceiptId,
                    lot.LotId,
                    lot.GrainId,
                    lot.UnitId,
                    lot.GradeCode,
                    Bags = lot.AvailableBags,
                    Weight = lot.AvailableWeight,
                    StorageRate = lot.MonthlyStorageRate,
                    AssessedValue = Math.Round(lot.AvailableWeight * lot.DeclaredRatePerUnit, 2),
                    UserId = userId
                }, tx, cancellationToken: ct);
            }

            await WriteAuditAsync(orgId, newReceiptId, "ISSUED", null, "ISSUED",
                $"Issued with {totalLots} lot(s), {totalBags} bags, {totalWeight:0.000} {first.UnitCode}", userId, tx, ct);

            return newReceiptId;
        }, cancellationToken: ct);

        return await GetByIdAsync(receiptId, ct);
    }

    public async Task<(byte[] PdfBytes, string FileName)> GeneratePdfAsync(
        long receiptId, bool isReprint, CancellationToken ct = default)
    {
        var receipt = await GetByIdAsync(receiptId, ct);
        if (isReprint)
        {
            await _dbHelper.ExecuteAsync(
                "UPDATE warehouse_receipt SET reprint_count = reprint_count + 1, modified_by = @UserId WHERE organization_id = @OrgId AND receipt_id = @ReceiptId;",
                new { UserId = _tenant.UserId, OrgId = receipt.OrganizationId, ReceiptId = receiptId }, cancellationToken: ct);
        }
        var token = await _dbHelper.ExecuteScalarAsync<Guid?>(
            "SELECT verification_token FROM warehouse_receipt WHERE organization_id = @OrgId AND receipt_id = @ReceiptId;",
            new { OrgId = receipt.OrganizationId, ReceiptId = receiptId }, cancellationToken: ct);
        var baseUrl = OrganizationBrandingLoader.ResolvePublicBaseUrl(_configuration, _httpContextAccessor);
        var verifyUrl = token.HasValue ? $"{baseUrl}/verify/receipt/{token.Value}" : null;
        var branding = await OrganizationBrandingLoader.LoadForPdfAsync(_dbHelper, receipt.OrganizationId, verifyUrl, ct);
        var pdfBytes = WarehouseReceiptPdfGenerator.Generate(receipt, isReprint, branding);

        await WriteAuditStandaloneAsync(
            receipt.OrganizationId, receiptId,
            isReprint ? "REPRINTED" : "PRINTED",
            receipt.ReceiptStatus, receipt.ReceiptStatus,
            isReprint ? "Duplicate copy printed/downloaded." : "Original receipt PDF generated.",
            _tenant.UserId, ct);

        var suffix = isReprint ? "_REPRINT" : "";
        return (pdfBytes, $"{receipt.ReceiptNo}{suffix}.pdf");
    }

    public async Task<WarehouseReceiptDto> RequestCancellationAsync(
        long receiptId, ReceiptCancellationRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var row = await LockReceiptForCancellationAsync(orgId, receiptId, tx, ct);
            if (row.ApprovalStatus == "PENDING")
            {
                throw new ConflictException("A cancellation request is already pending admin approval for this receipt.");
            }
            ReceiptValidationRules.ValidateReceiptCancellationEligible(
                row.IsCancelled, row.ReceiptStatus, row.PledgeStatus, row.ReleasedWeight);

            await _dbHelper.ExecuteAsync("""
                UPDATE warehouse_receipt
                SET approval_status = 'PENDING',
                    cancellation_reason = @Reason,
                    modified_by = @UserId
                WHERE organization_id = @OrgId AND receipt_id = @ReceiptId;
                """, new { Reason = request.Reason.Trim(), UserId = userId, OrgId = orgId, ReceiptId = receiptId }, tx, cancellationToken: ct);

            await WriteAuditAsync(orgId, receiptId, "CANCEL_REQUESTED", row.ReceiptStatus, "PENDING_CANCEL",
                request.Reason.Trim(), userId, tx, ct);
            return true;
        }, cancellationToken: ct);

        return await GetByIdAsync(receiptId, ct);
    }

    public async Task<WarehouseReceiptDto> ApproveCancellationAsync(
        long receiptId, ReceiptApprovalDecisionDto request, CancellationToken ct = default)
    {
        if (!_tenant.IsAdmin)
        {
            throw new ForbiddenException("Only organization administrators can approve receipt cancellations.");
        }

        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var row = await LockReceiptForCancellationAsync(orgId, receiptId, tx, ct);
            if (row.ApprovalStatus != "PENDING")
            {
                throw new AppException("Only a receipt with a PENDING cancellation request can be approved for cancellation.");
            }
            ReceiptValidationRules.ValidateReceiptCancellationEligible(
                row.IsCancelled, row.ReceiptStatus, row.PledgeStatus, row.ReleasedWeight);

            var reason = string.IsNullOrWhiteSpace(row.CancellationReason)
                ? (request.Remarks?.Trim() ?? "Approved cancellation by administrator.")
                : row.CancellationReason;

            await _dbHelper.ExecuteAsync("""
                UPDATE warehouse_receipt
                SET receipt_status = 'CANCELLED',
                    approval_status = 'APPROVED',
                    approved_by = @UserId,
                    approved_on = NOW(),
                    approval_remarks = @Remarks,
                    is_cancelled = TRUE,
                    cancelled_by = @UserId,
                    cancelled_on = NOW(),
                    cancellation_reason = @Reason,
                    modified_by = @UserId
                WHERE organization_id = @OrgId AND receipt_id = @ReceiptId;
                """,
                new { UserId = userId, Remarks = request.Remarks?.Trim(), Reason = reason, OrgId = orgId, ReceiptId = receiptId },
                tx, cancellationToken: ct);

            await _dbHelper.ExecuteAsync("""
                UPDATE receipt_detail
                SET line_status = 'CANCELLED', modified_by = @UserId
                WHERE organization_id = @OrgId AND receipt_id = @ReceiptId;
                """, new { UserId = userId, OrgId = orgId, ReceiptId = receiptId }, tx, cancellationToken: ct);

            await WriteAuditAsync(orgId, receiptId, "CANCEL_APPROVED", row.ReceiptStatus, "CANCELLED",
                request.Remarks?.Trim() ?? reason, userId, tx, ct);
            return true;
        }, cancellationToken: ct);

        return await GetByIdAsync(receiptId, ct);
    }

    public async Task<WarehouseReceiptDto> RejectCancellationAsync(
        long receiptId, ReceiptApprovalDecisionDto request, CancellationToken ct = default)
    {
        if (!_tenant.IsAdmin)
        {
            throw new ForbiddenException("Only organization administrators can reject receipt cancellations.");
        }

        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var row = await LockReceiptForCancellationAsync(orgId, receiptId, tx, ct);
            if (row.IsCancelled) throw new AppException("Receipt is already cancelled.");
            if (row.ApprovalStatus != "PENDING")
            {
                throw new AppException("Only a receipt with a PENDING cancellation request can be rejected.");
            }

            await _dbHelper.ExecuteAsync("""
                UPDATE warehouse_receipt
                SET approval_status = 'REJECTED',
                    approval_remarks = @Remarks,
                    approved_by = @UserId,
                    approved_on = NOW(),
                    cancellation_reason = NULL,
                    modified_by = @UserId
                WHERE organization_id = @OrgId AND receipt_id = @ReceiptId;
                """,
                new { Remarks = request.Remarks?.Trim(), UserId = userId, OrgId = orgId, ReceiptId = receiptId },
                tx, cancellationToken: ct);

            await WriteAuditAsync(orgId, receiptId, "CANCEL_REJECTED", "PENDING_CANCEL", row.ReceiptStatus,
                request.Remarks?.Trim() ?? "Cancellation request rejected.", userId, tx, ct);
            return true;
        }, cancellationToken: ct);

        return await GetByIdAsync(receiptId, ct);
    }

    private async Task<ReceiptCancelRow> LockReceiptForCancellationAsync(
        long orgId, long receiptId, IDbTransaction tx, CancellationToken ct)
    {
        const string sql = """
            SELECT
                wr.receipt_status, wr.approval_status, wr.pledge_status, wr.is_cancelled, wr.cancellation_reason,
                COALESCE((SELECT SUM(released_weight) FROM receipt_detail rd
                          WHERE rd.organization_id = wr.organization_id AND rd.receipt_id = wr.receipt_id), 0.000) AS released_weight
            FROM warehouse_receipt wr
            WHERE wr.organization_id = @OrgId AND wr.receipt_id = @ReceiptId
            FOR UPDATE;
            """;

        return await _dbHelper.QueryFirstOrDefaultAsync<ReceiptCancelRow>(
            sql, new { OrgId = orgId, ReceiptId = receiptId }, tx, cancellationToken: ct)
            ?? throw new NotFoundException("Warehouse receipt not found in your organization.");
    }

    private Task WriteAuditAsync(
        long orgId, long receiptId, string actionType, string? prevStatus, string? newStatus,
        string? remarks, long userId, IDbTransaction tx, CancellationToken ct)
        => _dbHelper.ExecuteAsync("""
            INSERT INTO warehouse_receipt_audit (
                organization_id, receipt_id, action_type, previous_status, new_status, action_remarks, performed_by
            )
            VALUES (@OrgId, @ReceiptId, @ActionType, @PrevStatus, @NewStatus, @Remarks, @UserId);
            """,
            new { OrgId = orgId, ReceiptId = receiptId, ActionType = actionType, PrevStatus = prevStatus, NewStatus = newStatus, Remarks = remarks, UserId = userId },
            tx, cancellationToken: ct);

    private Task WriteAuditStandaloneAsync(
        long orgId, long receiptId, string actionType, string? prevStatus, string? newStatus,
        string? remarks, long userId, CancellationToken ct)
        => _dbHelper.ExecuteAsync("""
            INSERT INTO warehouse_receipt_audit (
                organization_id, receipt_id, action_type, previous_status, new_status, action_remarks, performed_by
            )
            VALUES (@OrgId, @ReceiptId, @ActionType, @PrevStatus, @NewStatus, @Remarks, @UserId);
            """,
            new { OrgId = orgId, ReceiptId = receiptId, ActionType = actionType, PrevStatus = prevStatus, NewStatus = newStatus, Remarks = remarks, UserId = userId },
            cancellationToken: ct);

    private async Task<string> GenerateReceiptNumberAsync(long orgId, int year, IDbTransaction tx, CancellationToken ct)
    {
        await _dbHelper.ExecuteAsync(
            "SELECT pg_advisory_xact_lock(@LockKey);",
            new { LockKey = (orgId * 100000L) + 50000L + year }, tx, cancellationToken: ct);

        var prefix = $"WR-{year}-";
        var next = await _dbHelper.ExecuteScalarAsync<int>("""
            SELECT COALESCE(MAX(CAST(SPLIT_PART(receipt_no, '-', 3) AS INT)), 0) + 1
            FROM warehouse_receipt
            WHERE organization_id = @OrgId
              AND receipt_no LIKE @Prefix
              AND SPLIT_PART(receipt_no, '-', 3) ~ '^[0-9]+$';
            """, new { OrgId = orgId, Prefix = $"{prefix}%" }, tx, cancellationToken: ct);

        return ReceiptValidationRules.FormatReceiptNumber(year, next);
    }

    private sealed class LotReceiptRow
    {
        public long LotId { get; init; }
        public string LotNo { get; init; } = string.Empty;
        public long WarehouseId { get; init; }
        public long TraderId { get; init; }
        public long GrainId { get; init; }
        public long UnitId { get; init; }
        public string UnitCode { get; init; } = string.Empty;
        public string GradeCode { get; init; } = string.Empty;
        public int AvailableBags { get; init; }
        public decimal AvailableWeight { get; init; }
        public decimal MonthlyStorageRate { get; init; }
        public decimal DeclaredRatePerUnit { get; init; }
        public string LotStatus { get; init; } = string.Empty;
        public bool IsCancelled { get; init; }
    }

    private sealed class ReceiptCancelRow
    {
        public string ReceiptStatus { get; init; } = string.Empty;
        public string ApprovalStatus { get; init; } = string.Empty;
        public string PledgeStatus { get; init; } = string.Empty;
        public bool IsCancelled { get; init; }
        public string? CancellationReason { get; init; }
        public decimal ReleasedWeight { get; init; }
    }
}
