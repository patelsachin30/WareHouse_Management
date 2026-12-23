using System.Data;
using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using GrainStockPro.Api.Reports;

namespace GrainStockPro.Api.Managers;

public sealed class BillingManager : IBillingManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;

    public BillingManager(IDbHelper dbHelper, ICurrentTenantService tenant)
    {
        _dbHelper = dbHelper;
        _tenant = tenant;
    }

    public Task<IReadOnlyList<BillingRateConfigDto>> GetRateConfigsAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                c.rate_config_id, c.organization_id, c.warehouse_id, w.warehouse_name,
                c.grain_id, g.grain_name, c.config_code, c.config_name,
                c.charge_type, c.rate_method, c.rate_amount,
                c.min_bill_days, c.prorate_daily, c.days_in_month_basis,
                c.default_cgst_pct, c.default_sgst_pct, c.default_igst_pct, c.is_active
            FROM billing_rate_config c
            LEFT JOIN warehouse_master w ON w.organization_id = c.organization_id AND w.warehouse_id = c.warehouse_id
            LEFT JOIN grain_master g ON g.organization_id = c.organization_id AND g.grain_id = c.grain_id
            WHERE c.organization_id = @OrgId
            ORDER BY c.charge_type ASC, c.config_name ASC;
            """;

        return _dbHelper.QueryAsync<BillingRateConfigDto>(sql, new { OrgId = _tenant.OrganizationId }, cancellationToken: ct);
    }

    public async Task<BillingRateConfigDto> SaveRateConfigAsync(
        SaveBillingRateConfigRequestDto request, long? configId, CancellationToken ct = default)
    {
        if (!_tenant.IsAdmin) throw new ForbiddenException("Only administrators can configure billing rates.");
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;
        var code = request.ConfigCode.Trim().ToUpperInvariant();

        long id;
        if (configId.HasValue)
        {
            await _dbHelper.ExecuteAsync("""
                UPDATE billing_rate_config
                SET warehouse_id = @WarehouseId, grain_id = @GrainId,
                    config_code = @Code, config_name = @Name,
                    charge_type = @ChargeType, rate_method = @RateMethod,
                    rate_amount = @RateAmount, min_bill_days = @MinBillDays,
                    prorate_daily = @ProrateDaily, days_in_month_basis = @DaysInMonthBasis,
                    default_cgst_pct = @DefaultCgstPct, default_sgst_pct = @DefaultSgstPct,
                    default_igst_pct = @DefaultIgstPct, is_active = @IsActive, modified_by = @UserId
                WHERE organization_id = @OrgId AND rate_config_id = @Id;
                """,
                new
                {
                    request.WarehouseId, request.GrainId, Code = code, Name = request.ConfigName.Trim(),
                    request.ChargeType, request.RateMethod, request.RateAmount, request.MinBillDays,
                    request.ProrateDaily, request.DaysInMonthBasis, request.DefaultCgstPct,
                    request.DefaultSgstPct, request.DefaultIgstPct, request.IsActive, UserId = userId,
                    OrgId = orgId, Id = configId.Value
                }, cancellationToken: ct);
            id = configId.Value;
        }
        else
        {
            id = await _dbHelper.ExecuteScalarAsync<long>("""
                INSERT INTO billing_rate_config (
                    organization_id, warehouse_id, grain_id, config_code, config_name,
                    charge_type, rate_method, rate_amount, min_bill_days, prorate_daily,
                    days_in_month_basis, default_cgst_pct, default_sgst_pct, default_igst_pct,
                    is_active, created_by
                )
                VALUES (
                    @OrgId, @WarehouseId, @GrainId, @Code, @Name,
                    @ChargeType, @RateMethod, @RateAmount, @MinBillDays, @ProrateDaily,
                    @DaysInMonthBasis, @DefaultCgstPct, @DefaultSgstPct, @DefaultIgstPct,
                    @IsActive, @UserId
                )
                RETURNING rate_config_id;
                """,
                new
                {
                    OrgId = orgId, request.WarehouseId, request.GrainId, Code = code, Name = request.ConfigName.Trim(),
                    request.ChargeType, request.RateMethod, request.RateAmount, request.MinBillDays,
                    request.ProrateDaily, request.DaysInMonthBasis, request.DefaultCgstPct,
                    request.DefaultSgstPct, request.DefaultIgstPct, request.IsActive, UserId = userId
                }, cancellationToken: ct);
        }

        await WriteBillingAuditAsync(orgId, "RATE_CONFIG", id, configId.HasValue ? "UPDATED" : "CREATED",
            $"{request.ConfigName} ({request.RateMethod} @ {request.RateAmount:0.00})", request.RateAmount, userId, null, ct);

        return (await GetRateConfigsAsync(ct)).First(c => c.RateConfigId == id);
    }

    public async Task<ChargeCalculationPreviewDto> PreviewChargeAsync(
        CalculateChargeRequestDto request, CancellationToken ct = default)
    {
        var (lot, config) = await LoadLotAndConfigAsync(_tenant.OrganizationId, request.LotId, request.RateConfigId, null, ct);
        return BillingCalculator.Calculate(
            config, request.BillingFrom, request.BillingTo,
            lot.QuantityQuintals, lot.AvailableBags,
            request.OverrideRateAmount, request.DiscountAmount,
            request.CgstPct, request.SgstPct, request.IgstPct);
    }

    public async Task<PagedResult<StorageChargeDto>> GetChargesAsync(ChargeFilterDto filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var orgId = _tenant.OrganizationId;
        var chargeType = string.IsNullOrWhiteSpace(filter.ChargeType) ? null : filter.ChargeType.Trim().ToUpperInvariant();
        var status = string.IsNullOrWhiteSpace(filter.Status) ? null : filter.Status.Trim().ToUpperInvariant();

        const string whereSql = """
            WHERE c.organization_id = @OrgId
              AND (@TraderId::BIGINT IS NULL OR c.trader_id = @TraderId)
              AND (@LotId::BIGINT IS NULL OR c.lot_id = @LotId)
              AND (@ChargeType::TEXT IS NULL OR c.charge_type = @ChargeType)
              AND (@Status::TEXT IS NULL OR c.charge_status = @Status)
              AND (@FromDate::DATE IS NULL OR c.billing_from >= @FromDate)
              AND (@ToDate::DATE IS NULL OR c.billing_to <= @ToDate)
            """;

        var countSql = $"SELECT COUNT(*)::INT FROM storage_charges c {whereSql};";
        var listSql = $"""
            SELECT
                c.charge_id, c.charge_no, c.warehouse_id, w.warehouse_name,
                c.trader_id, t.business_name AS trader_name,
                c.lot_id, l.lot_no, g.grain_name, c.charge_type,
                c.billing_from, c.billing_to, c.billing_days, c.billable_weight, u.unit_code,
                c.rate_per_unit, c.base_amount, c.discount_amount, c.taxable_amount,
                c.cgst_pct, c.sgst_pct, c.igst_pct, c.tax_amount,
                c.total_amount, c.paid_amount, c.balance_amount,
                c.due_date, c.remarks, c.charge_status, c.is_cancelled, c.created_on
            FROM storage_charges c
            INNER JOIN warehouse_master w ON w.organization_id = c.organization_id AND w.warehouse_id = c.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = c.organization_id AND t.trader_id = c.trader_id
            INNER JOIN lot_master l ON l.organization_id = c.organization_id AND l.lot_id = c.lot_id
            INNER JOIN grain_master g ON g.organization_id = l.organization_id AND g.grain_id = l.grain_id
            INNER JOIN unit_master u ON u.organization_id = c.organization_id AND u.unit_id = c.unit_id
            {whereSql}
            ORDER BY c.created_on DESC, c.charge_id DESC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new
        {
            OrgId = orgId, filter.TraderId, filter.LotId, ChargeType = chargeType, Status = status,
            filter.FromDate, filter.ToDate, PageSize = pageSize, Offset = offset
        };

        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<StorageChargeDto>(listSql, param, cancellationToken: ct);
        return PagedResult<StorageChargeDto>.Create(items, total, page, pageSize);
    }

    public async Task<StorageChargeDto> CreateChargeAsync(CalculateChargeRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        var chargeId = await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var (lot, config) = await LoadLotAndConfigAsync(orgId, request.LotId, request.RateConfigId, tx, ct);

            var calc = BillingCalculator.Calculate(
                config, request.BillingFrom, request.BillingTo,
                lot.QuantityQuintals, lot.AvailableBags,
                request.OverrideRateAmount, request.DiscountAmount,
                request.CgstPct, request.SgstPct, request.IgstPct);

            var cgst = request.CgstPct ?? config.DefaultCgstPct;
            var sgst = request.SgstPct ?? config.DefaultSgstPct;
            var igst = request.IgstPct ?? config.DefaultIgstPct;
            var chargeNo = await GenerateSeqAsync(orgId, "CHG", request.BillingTo.Year, "storage_charges", "charge_no", 80000L, tx, ct);

            const string insertSql = """
                INSERT INTO storage_charges (
                    organization_id, charge_no, warehouse_id, trader_id, lot_id,
                    charge_type, billing_from, billing_to, billing_days, billable_weight, unit_id,
                    rate_per_unit, base_amount, discount_amount, taxable_amount,
                    cgst_pct, sgst_pct, igst_pct, tax_amount, total_amount,
                    paid_amount, balance_amount, due_date, remarks,
                    charge_status, approval_status, approved_by, approved_on, created_by
                )
                VALUES (
                    @OrgId, @ChargeNo, @WarehouseId, @TraderId, @LotId,
                    @ChargeType, @BillingFrom, @BillingTo, @BillingDays, @BillableWeight, @UnitId,
                    @RatePerUnit, @BaseAmount, @DiscountAmount, @TaxableAmount,
                    @Cgst, @Sgst, @Igst, @TaxAmount, @TotalAmount,
                    0.00, @TotalAmount, @DueDate, @Remarks,
                    'BILLED', 'APPROVED', @UserId, NOW(), @UserId
                )
                RETURNING charge_id;
                """;

            var newChargeId = await _dbHelper.ExecuteScalarAsync<long>(insertSql, new
            {
                OrgId = orgId, ChargeNo = chargeNo, lot.WarehouseId, lot.TraderId, lot.LotId,
                config.ChargeType, request.BillingFrom, request.BillingTo,
                BillingDays = calc.EffectiveDays, BillableWeight = lot.AvailableWeight > 0 ? lot.AvailableWeight : 1m,
                lot.UnitId, calc.RatePerUnit, calc.BaseAmount, calc.DiscountAmount, calc.TaxableAmount,
                Cgst = cgst, Sgst = sgst, Igst = igst, calc.TaxAmount, calc.TotalAmount,
                DueDate = request.DueDate ?? request.BillingTo.AddDays(15),
                Remarks = request.Remarks?.Trim() ?? calc.CalculationFormula,
                UserId = userId
            }, tx, cancellationToken: ct);

            // Update Trader current balance & post immutable DEBIT in Trader_Ledger
            var newBalance = await AdjustTraderBalanceAndLedgerAsync(
                orgId, lot.WarehouseId, lot.TraderId, "CHARGE", newChargeId, "DEBIT",
                calc.TotalAmount, $"{config.ChargeType} bill {chargeNo} ({lot.LotNo}): {calc.CalculationFormula}",
                userId, tx, ct);

            await WriteBillingAuditAsync(orgId, "CHARGE", newChargeId, "CREATED",
                $"{chargeNo} billed ({calc.CalculationFormula}); balance ₹{newBalance:0.00}", calc.TotalAmount, userId, tx, ct);

            return newChargeId;
        }, cancellationToken: ct);

        return await GetChargeByIdAsync(chargeId, ct);
    }

    public async Task<StorageChargeDto> CancelChargeAsync(
        long chargeId, CancelBillingItemRequestDto request, CancellationToken ct = default)
    {
        if (!_tenant.IsAdmin) throw new ForbiddenException("Only administrators can cancel charges.");
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            var row = await _dbHelper.QueryFirstOrDefaultAsync<ChargeLockRow>("""
                SELECT charge_no, warehouse_id, trader_id, total_amount, paid_amount, balance_amount, is_cancelled
                FROM storage_charges WHERE organization_id = @OrgId AND charge_id = @ChargeId FOR UPDATE;
                """, new { OrgId = orgId, ChargeId = chargeId }, tx, cancellationToken: ct)
                ?? throw new NotFoundException("Charge bill not found.");

            if (row.IsCancelled) throw new AppException("Charge is already cancelled.");
            if (row.PaidAmount > 0) throw new AppException("Cannot cancel a charge that has payments recorded against it.");

            await _dbHelper.ExecuteAsync("""
                UPDATE storage_charges
                SET charge_status = 'CANCELLED', is_cancelled = TRUE,
                    cancelled_by = @UserId, cancelled_on = NOW(), cancellation_reason = @Reason, modified_by = @UserId
                WHERE organization_id = @OrgId AND charge_id = @ChargeId;
                """, new { UserId = userId, Reason = request.Reason.Trim(), OrgId = orgId, ChargeId = chargeId }, tx, cancellationToken: ct);

            await AdjustTraderBalanceAndLedgerAsync(
                orgId, row.WarehouseId, row.TraderId, "REVERSAL", chargeId, "CREDIT",
                row.TotalAmount, $"Reversal of cancelled charge {row.ChargeNo}: {request.Reason.Trim()}", userId, tx, ct);

            await WriteBillingAuditAsync(orgId, "CHARGE", chargeId, "CANCELLED", request.Reason.Trim(), row.TotalAmount, userId, tx, ct);
            return true;
        }, cancellationToken: ct);

        return await GetChargeByIdAsync(chargeId, ct);
    }

    public async Task<PagedResult<PaymentDto>> GetPaymentsAsync(
        long? traderId, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var orgId = _tenant.OrganizationId;

        const string countSql = """
            SELECT COUNT(*)::INT FROM payment_transaction
            WHERE organization_id = @OrgId AND (@TraderId::BIGINT IS NULL OR trader_id = @TraderId);
            """;

        const string listSql = """
            SELECT
                p.payment_id, o.organization_name, p.payment_no, p.payment_date,
                w.warehouse_name, CONCAT_WS(', ', w.address_line1, w.city, w.state, w.pincode) AS warehouse_address,
                p.trader_id, t.business_name AS trader_name, t.mobile_no AS trader_mobile,
                p.charge_id, sc.charge_no, p.payment_type, p.payment_mode,
                p.reference_no, p.bank_name, p.payment_amount, p.allocated_amount, p.unallocated_amount,
                p.payment_status, p.remarks, p.is_cancelled, p.created_on
            FROM payment_transaction p
            INNER JOIN organization_master o ON o.organization_id = p.organization_id
            INNER JOIN warehouse_master w ON w.organization_id = p.organization_id AND w.warehouse_id = p.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = p.organization_id AND t.trader_id = p.trader_id
            LEFT JOIN storage_charges sc ON sc.organization_id = p.organization_id AND sc.charge_id = p.charge_id
            WHERE p.organization_id = @OrgId AND (@TraderId::BIGINT IS NULL OR p.trader_id = @TraderId)
            ORDER BY p.payment_date DESC, p.payment_id DESC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new { OrgId = orgId, TraderId = traderId, PageSize = pageSize, Offset = offset };
        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<PaymentDto>(listSql, param, cancellationToken: ct);
        return PagedResult<PaymentDto>.Create(items, total, page, pageSize);
    }

    public async Task<PaymentDto> RecordPaymentAsync(RecordPaymentRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        var paymentId = await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            decimal allocated = 0m;
            if (request.ChargeId.HasValue)
            {
                var charge = await _dbHelper.QueryFirstOrDefaultAsync<ChargeLockRow>("""
                    SELECT charge_no, warehouse_id, trader_id, total_amount, paid_amount, balance_amount, is_cancelled
                    FROM storage_charges WHERE organization_id = @OrgId AND charge_id = @ChargeId FOR UPDATE;
                    """, new { OrgId = orgId, ChargeId = request.ChargeId.Value }, tx, cancellationToken: ct)
                    ?? throw new NotFoundException("Charge bill not found.");

                if (charge.IsCancelled) throw new AppException("Cannot record payment against a cancelled charge.");
                if (charge.TraderId != request.TraderId) throw new AppException("Selected charge does not belong to the selected trader.");

                BillingCalculator.ValidatePaymentAllocation(request.PaymentAmount, charge.BalanceAmount);
                allocated = request.PaymentAmount;

                var newBalance = Math.Round(charge.BalanceAmount - request.PaymentAmount, 2);
                var newStatus = BillingCalculator.ComputeChargeStatusAfterPayment(newBalance);

                await _dbHelper.ExecuteAsync("""
                    UPDATE storage_charges
                    SET paid_amount = paid_amount + @Amount,
                        balance_amount = @NewBalance,
                        charge_status = @NewStatus,
                        modified_by = @UserId
                    WHERE organization_id = @OrgId AND charge_id = @ChargeId;
                    """,
                    new { Amount = request.PaymentAmount, NewBalance = newBalance, NewStatus = newStatus, UserId = userId, OrgId = orgId, ChargeId = request.ChargeId.Value },
                    tx, cancellationToken: ct);
            }
            else
            {
                BillingCalculator.ValidatePaymentAllocation(request.PaymentAmount, null);
            }

            var unallocated = Math.Round(request.PaymentAmount - allocated, 2);
            var paymentNo = await GenerateSeqAsync(orgId, "PAY", request.PaymentDate.Year, "payment_transaction", "payment_no", 90000L, tx, ct);

            const string insertPaySql = """
                INSERT INTO payment_transaction (
                    organization_id, payment_no, payment_date, warehouse_id, trader_id, charge_id,
                    payment_type, payment_mode, reference_no, bank_name,
                    payment_amount, allocated_amount, unallocated_amount, remarks,
                    payment_status, approval_status, approved_by, approved_on, created_by
                )
                VALUES (
                    @OrgId, @PaymentNo, @PaymentDate, @WarehouseId, @TraderId, @ChargeId,
                    @PaymentType, @PaymentMode, @ReferenceNo, @BankName,
                    @PaymentAmount, @Allocated, @Unallocated, @Remarks,
                    'CLEARED', 'APPROVED', @UserId, NOW(), @UserId
                )
                RETURNING payment_id;
                """;

            var newPaymentId = await _dbHelper.ExecuteScalarAsync<long>(insertPaySql, new
            {
                OrgId = orgId, PaymentNo = paymentNo, request.PaymentDate, request.WarehouseId, request.TraderId,
                request.ChargeId, request.PaymentType, request.PaymentMode,
                ReferenceNo = string.IsNullOrWhiteSpace(request.ReferenceNo) ? null : request.ReferenceNo.Trim(),
                BankName = request.BankName?.Trim(), request.PaymentAmount,
                Allocated = allocated, Unallocated = unallocated,
                Remarks = request.Remarks?.Trim(), UserId = userId
            }, tx, cancellationToken: ct);

            var entryType = request.PaymentType == "REFUND" ? "DEBIT" : "CREDIT";
            await AdjustTraderBalanceAndLedgerAsync(
                orgId, request.WarehouseId, request.TraderId, "PAYMENT", newPaymentId, entryType,
                request.PaymentAmount, $"{request.PaymentMode} payment {paymentNo}" +
                (string.IsNullOrWhiteSpace(request.ReferenceNo) ? "" : $" (Ref: {request.ReferenceNo.Trim()})"),
                userId, tx, ct);

            await WriteBillingAuditAsync(orgId, "PAYMENT", newPaymentId, "CREATED",
                $"{paymentNo} {request.PaymentMode} ₹{request.PaymentAmount:0.00}", request.PaymentAmount, userId, tx, ct);

            return newPaymentId;
        }, cancellationToken: ct);

        return await GetPaymentByIdAsync(paymentId, ct);
    }

    public async Task<(byte[] PdfBytes, string FileName)> GeneratePaymentReceiptPdfAsync(long paymentId, CancellationToken ct = default)
    {
        var payment = await GetPaymentByIdAsync(paymentId, ct);
        var bytes = PaymentReceiptPdfGenerator.Generate(payment);
        await WriteBillingAuditAsync(_tenant.OrganizationId, "PAYMENT", paymentId, "PDF_GENERATED",
            $"Payment receipt PDF generated for {payment.PaymentNo}", payment.PaymentAmount, _tenant.UserId, null, ct);
        return (bytes, $"{payment.PaymentNo}.pdf");
    }

    public async Task<PagedResult<TraderLedgerEntryDto>> GetTraderLedgerAsync(
        long? traderId, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var orgId = _tenant.OrganizationId;

        const string countSql = """
            SELECT COUNT(*)::INT FROM trader_ledger
            WHERE organization_id = @OrgId AND (@TraderId::BIGINT IS NULL OR trader_id = @TraderId);
            """;

        const string listSql = """
            SELECT
                tl.trader_ledger_id, tl.entry_no, tl.entry_date,
                w.warehouse_name, t.business_name AS trader_name,
                tl.source_type, tl.entry_type, tl.debit_amount, tl.credit_amount,
                tl.running_balance, tl.narration, u.full_name AS created_by_name
            FROM trader_ledger tl
            INNER JOIN warehouse_master w ON w.organization_id = tl.organization_id AND w.warehouse_id = tl.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = tl.organization_id AND t.trader_id = tl.trader_id
            LEFT JOIN user_master u ON u.user_id = tl.created_by
            WHERE tl.organization_id = @OrgId AND (@TraderId::BIGINT IS NULL OR tl.trader_id = @TraderId)
            ORDER BY tl.entry_date DESC, tl.trader_ledger_id DESC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new { OrgId = orgId, TraderId = traderId, PageSize = pageSize, Offset = offset };
        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<TraderLedgerEntryDto>(listSql, param, cancellationToken: ct);
        return PagedResult<TraderLedgerEntryDto>.Create(items, total, page, pageSize);
    }

    public Task<IReadOnlyList<TraderOutstandingSummaryDto>> GetOutstandingSummaryAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                t.trader_id, t.trader_code, t.business_name AS trader_name,
                COALESCE(SUM(CASE WHEN c.is_cancelled = FALSE THEN c.total_amount ELSE 0 END), 0.00) AS total_billed,
                COALESCE(SUM(CASE WHEN c.is_cancelled = FALSE THEN c.paid_amount ELSE 0 END), 0.00) AS total_paid,
                t.current_balance AS outstanding_balance,
                COUNT(CASE WHEN c.is_cancelled = FALSE AND c.balance_amount > 0 THEN 1 END)::INT AS open_invoices
            FROM trader_master t
            LEFT JOIN storage_charges c ON c.organization_id = t.organization_id AND c.trader_id = t.trader_id
            WHERE t.organization_id = @OrgId AND t.is_active = TRUE
            GROUP BY t.trader_id, t.trader_code, t.business_name, t.current_balance
            ORDER BY t.current_balance DESC, t.business_name ASC;
            """;

        return _dbHelper.QueryAsync<TraderOutstandingSummaryDto>(sql, new { OrgId = _tenant.OrganizationId }, cancellationToken: ct);
    }

    private async Task<StorageChargeDto> GetChargeByIdAsync(long chargeId, CancellationToken ct)
    {
        const string sql = """
            SELECT
                c.charge_id, c.charge_no, c.warehouse_id, w.warehouse_name,
                c.trader_id, t.business_name AS trader_name,
                c.lot_id, l.lot_no, g.grain_name, c.charge_type,
                c.billing_from, c.billing_to, c.billing_days, c.billable_weight, u.unit_code,
                c.rate_per_unit, c.base_amount, c.discount_amount, c.taxable_amount,
                c.cgst_pct, c.sgst_pct, c.igst_pct, c.tax_amount,
                c.total_amount, c.paid_amount, c.balance_amount,
                c.due_date, c.remarks, c.charge_status, c.is_cancelled, c.created_on
            FROM storage_charges c
            INNER JOIN warehouse_master w ON w.organization_id = c.organization_id AND w.warehouse_id = c.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = c.organization_id AND t.trader_id = c.trader_id
            INNER JOIN lot_master l ON l.organization_id = c.organization_id AND l.lot_id = c.lot_id
            INNER JOIN grain_master g ON g.organization_id = l.organization_id AND g.grain_id = l.grain_id
            INNER JOIN unit_master u ON u.organization_id = c.organization_id AND u.unit_id = c.unit_id
            WHERE c.organization_id = @OrgId AND c.charge_id = @ChargeId;
            """;
        return await _dbHelper.QueryFirstOrDefaultAsync<StorageChargeDto>(
            sql, new { OrgId = _tenant.OrganizationId, ChargeId = chargeId }, cancellationToken: ct)
            ?? throw new NotFoundException("Charge bill not found.");
    }

    private async Task<PaymentDto> GetPaymentByIdAsync(long paymentId, CancellationToken ct)
    {
        const string sql = """
            SELECT
                p.payment_id, o.organization_name, p.payment_no, p.payment_date,
                w.warehouse_name, CONCAT_WS(', ', w.address_line1, w.city, w.state, w.pincode) AS warehouse_address,
                p.trader_id, t.business_name AS trader_name, t.mobile_no AS trader_mobile,
                p.charge_id, sc.charge_no, p.payment_type, p.payment_mode,
                p.reference_no, p.bank_name, p.payment_amount, p.allocated_amount, p.unallocated_amount,
                p.payment_status, p.remarks, p.is_cancelled, p.created_on
            FROM payment_transaction p
            INNER JOIN organization_master o ON o.organization_id = p.organization_id
            INNER JOIN warehouse_master w ON w.organization_id = p.organization_id AND w.warehouse_id = p.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = p.organization_id AND t.trader_id = p.trader_id
            LEFT JOIN storage_charges sc ON sc.organization_id = p.organization_id AND sc.charge_id = p.charge_id
            WHERE p.organization_id = @OrgId AND p.payment_id = @PaymentId;
            """;
        return await _dbHelper.QueryFirstOrDefaultAsync<PaymentDto>(
            sql, new { OrgId = _tenant.OrganizationId, PaymentId = paymentId }, cancellationToken: ct)
            ?? throw new NotFoundException("Payment not found.");
    }

    private async Task<(LotBillRow Lot, BillingRateConfigDto Config)> LoadLotAndConfigAsync(
        long orgId, long lotId, long configId, IDbTransaction? tx, CancellationToken ct)
    {
        const string lotSql = """
            SELECT
                l.lot_id, l.lot_no, l.warehouse_id, l.trader_id, l.unit_id,
                l.available_bags, l.available_weight,
                ROUND(l.available_weight * (u.base_factor_kg / 100.0), 3) AS quantity_quintals
            FROM lot_master l
            INNER JOIN unit_master u ON u.organization_id = l.organization_id AND u.unit_id = l.unit_id
            WHERE l.organization_id = @OrgId AND l.lot_id = @LotId AND l.is_cancelled = FALSE;
            """;
        var lot = await _dbHelper.QueryFirstOrDefaultAsync<LotBillRow>(lotSql, new { OrgId = orgId, LotId = lotId }, tx, cancellationToken: ct)
            ?? throw new NotFoundException("Lot not found in your organization.");

        const string cfgSql = """
            SELECT rate_config_id, organization_id, warehouse_id, grain_id, config_code, config_name,
                   charge_type, rate_method, rate_amount, min_bill_days, prorate_daily, days_in_month_basis,
                   default_cgst_pct, default_sgst_pct, default_igst_pct, is_active
            FROM billing_rate_config
            WHERE organization_id = @OrgId AND rate_config_id = @ConfigId AND is_active = TRUE;
            """;
        var config = await _dbHelper.QueryFirstOrDefaultAsync<BillingRateConfigDto>(cfgSql, new { OrgId = orgId, ConfigId = configId }, tx, cancellationToken: ct)
            ?? throw new NotFoundException("Selected billing rate configuration not found or inactive.");

        return (lot, config);
    }

    private async Task<decimal> AdjustTraderBalanceAndLedgerAsync(
        long orgId, long warehouseId, long traderId, string sourceType, long sourceId,
        string entryType, decimal amount, string narration, long userId, IDbTransaction tx, CancellationToken ct)
    {
        var currentBalance = await _dbHelper.ExecuteScalarAsync<decimal>(
            "SELECT current_balance FROM trader_master WHERE organization_id = @OrgId AND trader_id = @TraderId FOR UPDATE;",
            new { OrgId = orgId, TraderId = traderId }, tx, cancellationToken: ct);

        var delta = entryType == "DEBIT" ? amount : -amount;
        var newBalance = Math.Round(currentBalance + delta, 2);

        await _dbHelper.ExecuteAsync(
            "UPDATE trader_master SET current_balance = @NewBalance, modified_by = @UserId WHERE organization_id = @OrgId AND trader_id = @TraderId;",
            new { NewBalance = newBalance, UserId = userId, OrgId = orgId, TraderId = traderId }, tx, cancellationToken: ct);

        var entryNo = await GenerateSeqAsync(orgId, "TRL", DateTime.UtcNow.Year, "trader_ledger", "entry_no", 95000L, tx, ct);
        await _dbHelper.ExecuteAsync("""
            INSERT INTO trader_ledger (
                organization_id, entry_no, entry_date, warehouse_id, trader_id,
                source_type, source_id, entry_type, debit_amount, credit_amount, running_balance, narration, created_by
            )
            VALUES (
                @OrgId, @EntryNo, NOW(), @WarehouseId, @TraderId,
                @SourceType, @SourceId, @EntryType, @Debit, @Credit, @RunningBalance, @Narration, @UserId
            );
            """,
            new
            {
                OrgId = orgId, EntryNo = entryNo, WarehouseId = warehouseId, TraderId = traderId,
                SourceType = sourceType, SourceId = sourceId, EntryType = entryType,
                Debit = entryType == "DEBIT" ? amount : 0.00m,
                Credit = entryType == "CREDIT" ? amount : 0.00m,
                RunningBalance = newBalance, Narration = narration, UserId = userId
            }, tx, cancellationToken: ct);

        return newBalance;
    }

    private Task WriteBillingAuditAsync(
        long orgId, string entityType, long entityId, string actionType, string? remarks,
        decimal? amount, long userId, IDbTransaction? tx, CancellationToken ct)
        => _dbHelper.ExecuteAsync("""
            INSERT INTO billing_audit_log (
                organization_id, entity_type, entity_id, action_type, action_remarks, amount_snapshot, performed_by
            )
            VALUES (@OrgId, @EntityType, @EntityId, @ActionType, @Remarks, @Amount, @UserId);
            """,
            new { OrgId = orgId, EntityType = entityType, EntityId = entityId, ActionType = actionType, Remarks = remarks, Amount = amount, UserId = userId },
            tx, cancellationToken: ct);

    private async Task<string> GenerateSeqAsync(
        long orgId, string prefixCode, int year, string table, string col, long lockOffset, IDbTransaction tx, CancellationToken ct)
    {
        await _dbHelper.ExecuteAsync(
            "SELECT pg_advisory_xact_lock(@LockKey);",
            new { LockKey = (orgId * 100000L) + lockOffset + year }, tx, cancellationToken: ct);
        var prefix = $"{prefixCode}-{year}-";
        var next = await _dbHelper.ExecuteScalarAsync<int>($"""
            SELECT COALESCE(MAX(CAST(SPLIT_PART({col}, '-', 3) AS INT)), 0) + 1
            FROM {table}
            WHERE organization_id = @OrgId AND {col} LIKE @Prefix AND SPLIT_PART({col}, '-', 3) ~ '^[0-9]+$';
            """, new { OrgId = orgId, Prefix = $"{prefix}%" }, tx, cancellationToken: ct);
        return $"{prefix}{next:D6}";
    }

    private sealed class LotBillRow
    {
        public long LotId { get; init; }
        public string LotNo { get; init; } = string.Empty;
        public long WarehouseId { get; init; }
        public long TraderId { get; init; }
        public long UnitId { get; init; }
        public int AvailableBags { get; init; }
        public decimal AvailableWeight { get; init; }
        public decimal QuantityQuintals { get; init; }
    }

    private sealed class ChargeLockRow
    {
        public string ChargeNo { get; init; } = string.Empty;
        public long WarehouseId { get; init; }
        public long TraderId { get; init; }
        public decimal TotalAmount { get; init; }
        public decimal PaidAmount { get; init; }
        public decimal BalanceAmount { get; init; }
        public bool IsCancelled { get; init; }
    }
}
