using System.Globalization;
using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using GrainStockPro.Api.Reports;

namespace GrainStockPro.Api.Managers;

public sealed class ReportManager : IReportManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;

    private static readonly IReadOnlyList<ReportDefinitionDto> Catalog =
    [
        new() { ReportKey = "daily-inward",      Title = "Daily Inward Register",      Category = "Operations", Description = "Vehicle deposits, net weights, bags, and lot readiness." },
        new() { ReportKey = "daily-outward",     Title = "Daily Outward Register",     Category = "Operations", Description = "Partial/full dispatches, vehicles, and gate passes." },
        new() { ReportKey = "trader-stock",      Title = "Trader-wise Stock",          Category = "Inventory",  Description = "Active stock aggregated per trader in Quintals." },
        new() { ReportKey = "lot-stock",         Title = "Lot-wise Stock",             Category = "Inventory",  Description = "Initial, released, and available balances per lot." },
        new() { ReportKey = "godown-stock",      Title = "Godown-wise Stock",          Category = "Inventory",  Description = "Occupied capacity and utilization per godown." },
        new() { ReportKey = "stack-stock",       Title = "Stack-wise Stock",           Category = "Inventory",  Description = "Current bags, weight, and status per stack." },
        new() { ReportKey = "grain-stock",       Title = "Grain-wise Stock",           Category = "Inventory",  Description = "Commodity totals across lots (Wheat, Chana, etc.)." },
        new() { ReportKey = "receipt-register",  Title = "Warehouse Receipt Register", Category = "Documents",  Description = "Issued, partial/full released, and cancelled receipts." },
        new() { ReportKey = "stock-ledger",      Title = "Stock Ledger",               Category = "Audit",      Description = "Immutable IN/OUT/REVERSAL stock movement history." },
        new() { ReportKey = "storage-charges",   Title = "Storage Charges Report",     Category = "Billing",    Description = "Billed storage/handling charges, taxes, and balances." },
        new() { ReportKey = "payment-register",  Title = "Payment Register",           Category = "Billing",    Description = "Cash/NEFT/UPI/Cheque payments and references." },
        new() { ReportKey = "outstanding",       Title = "Outstanding Report",         Category = "Billing",    Description = "Trader-wise billed, paid, and open balances." }
    ];

    public ReportManager(IDbHelper dbHelper, ICurrentTenantService tenant)
    {
        _dbHelper = dbHelper;
        _tenant = tenant;
    }

    public IReadOnlyList<ReportDefinitionDto> GetCatalog() => Catalog;

    public async Task<ReportTableResultDto> RunReportAsync(
        string reportKey, ReportFilterDto filter, bool forExport = false, CancellationToken ct = default)
    {
        var key = reportKey.Trim().ToLowerInvariant();
        var def = Catalog.FirstOrDefault(c => c.ReportKey == key)
            ?? throw new NotFoundException($"Unknown report key '{reportKey}'.");

        var orgId = _tenant.OrganizationId;
        var page = Math.Max(1, filter.Page);
        var pageSize = forExport ? 5000 : Math.Clamp(filter.PageSize, 1, 100);
        var offset = forExport ? 0 : (page - 1) * pageSize;

        var param = new
        {
            OrgId = orgId,
            filter.FromDate,
            filter.ToDate,
            filter.TraderId,
            filter.WarehouseId,
            filter.GrainId,
            PageSize = pageSize,
            Offset = offset
        };

        var (columns, countSql, dataSql, rowMapper) = BuildReportQuery(key);
        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var rawRows = await _dbHelper.QueryAsync<dynamic>(dataSql, param, cancellationToken: ct);
        var mappedRows = rawRows.Select(r => rowMapper((IDictionary<string, object>)r)).ToList();

        var filterSummary = BuildFilterSummary(filter);
        if (forExport && total > pageSize)
        {
            filterSummary = $"{filterSummary} [WARNING: Export capped at first {pageSize:N0} of {total:N0} rows. Narrow date filters to export remaining records.]";
        }

        return new ReportTableResultDto
        {
            ReportKey = def.ReportKey,
            Title = def.Title,
            FilterSummary = filterSummary,
            Columns = columns,
            Rows = mappedRows,
            TotalCount = total,
            Page = page,
            PageSize = pageSize,
            GeneratedAtUtc = DateTimeOffset.UtcNow
        };
    }

    public async Task<(byte[] Bytes, string FileName)> ExportExcelAsync(
        string reportKey, ReportFilterDto filter, CancellationToken ct = default)
    {
        var report = await RunReportAsync(reportKey, filter, forExport: true, ct);
        return (SimpleXlsxExporter.Export(report), $"{report.ReportKey}_{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    public async Task<(byte[] Bytes, string FileName)> ExportPdfAsync(
        string reportKey, ReportFilterDto filter, CancellationToken ct = default)
    {
        var report = await RunReportAsync(reportKey, filter, forExport: true, ct);
        var orgName = string.IsNullOrWhiteSpace(_tenant.OrganizationName) ? "GrainStock Pro" : _tenant.OrganizationName;
        return (TabularReportPdfGenerator.Generate(report, orgName), $"{report.ReportKey}_{DateTime.UtcNow:yyyyMMdd}.pdf");
    }

    private static (string[] Columns, string CountSql, string DataSql, Func<IDictionary<string, object>, IReadOnlyList<string>> Mapper)
        BuildReportQuery(string key) => key switch
    {
        "daily-inward" => (
            ["Inward No", "Date", "Trader", "Warehouse", "Grain", "Vehicle", "Bags", "Net Weight", "Unit", "Status"],
            """
            SELECT COUNT(*)::INT FROM inward_transaction i
            WHERE i.organization_id = @OrgId
              AND (@FromDate::DATE IS NULL OR i.inward_date >= @FromDate)
              AND (@ToDate::DATE IS NULL OR i.inward_date <= @ToDate)
              AND (@TraderId::BIGINT IS NULL OR i.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR i.warehouse_id = @WarehouseId)
              AND (@GrainId::BIGINT IS NULL OR i.grain_id = @GrainId);
            """,
            """
            SELECT i.inward_no, i.inward_date, t.business_name, w.warehouse_name, g.grain_name, i.vehicle_no, i.actual_bags, i.actual_net_weight, u.unit_code, i.inward_status
            FROM inward_transaction i
            JOIN trader_master t ON t.organization_id = i.organization_id AND t.trader_id = i.trader_id
            JOIN warehouse_master w ON w.organization_id = i.organization_id AND w.warehouse_id = i.warehouse_id
            JOIN grain_master g ON g.organization_id = i.organization_id AND g.grain_id = i.grain_id
            JOIN unit_master u ON u.organization_id = i.organization_id AND u.unit_id = i.unit_id
            WHERE i.organization_id = @OrgId
              AND (@FromDate::DATE IS NULL OR i.inward_date >= @FromDate)
              AND (@ToDate::DATE IS NULL OR i.inward_date <= @ToDate)
              AND (@TraderId::BIGINT IS NULL OR i.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR i.warehouse_id = @WarehouseId)
              AND (@GrainId::BIGINT IS NULL OR i.grain_id = @GrainId)
            ORDER BY i.inward_date DESC, i.inward_id DESC LIMIT @PageSize OFFSET @Offset;
            """,
            d => [S(d,"inward_no"), D(d,"inward_date"), S(d,"business_name"), S(d,"warehouse_name"), S(d,"grain_name"), S(d,"vehicle_no"), I(d,"actual_bags"), N3(d,"actual_net_weight"), S(d,"unit_code"), S(d,"inward_status")]),

        "daily-outward" => (
            ["Outward No", "Date", "Trader", "Warehouse", "Vehicle", "Type", "Bags", "Net Weight", "Unit", "Status"],
            """
            SELECT COUNT(*)::INT FROM outward_transaction o
            WHERE o.organization_id = @OrgId
              AND (@FromDate::DATE IS NULL OR o.outward_date >= @FromDate)
              AND (@ToDate::DATE IS NULL OR o.outward_date <= @ToDate)
              AND (@TraderId::BIGINT IS NULL OR o.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR o.warehouse_id = @WarehouseId);
            """,
            """
            SELECT o.outward_no, o.outward_date, t.business_name, w.warehouse_name, o.vehicle_no, o.release_type, o.total_bags, o.total_net_weight, u.unit_code, o.outward_status
            FROM outward_transaction o
            JOIN trader_master t ON t.organization_id = o.organization_id AND t.trader_id = o.trader_id
            JOIN warehouse_master w ON w.organization_id = o.organization_id AND w.warehouse_id = o.warehouse_id
            JOIN unit_master u ON u.organization_id = o.organization_id AND u.unit_id = o.unit_id
            WHERE o.organization_id = @OrgId
              AND (@FromDate::DATE IS NULL OR o.outward_date >= @FromDate)
              AND (@ToDate::DATE IS NULL OR o.outward_date <= @ToDate)
              AND (@TraderId::BIGINT IS NULL OR o.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR o.warehouse_id = @WarehouseId)
            ORDER BY o.outward_date DESC, o.outward_id DESC LIMIT @PageSize OFFSET @Offset;
            """,
            d => [S(d,"outward_no"), D(d,"outward_date"), S(d,"business_name"), S(d,"warehouse_name"), S(d,"vehicle_no"), S(d,"release_type"), I(d,"total_bags"), N3(d,"total_net_weight"), S(d,"unit_code"), S(d,"outward_status")]),

        "trader-stock" => (
            ["Trader Code", "Trader Name", "Active Lots", "Total Bags", "Stock (Qtl)"],
            "SELECT COUNT(*)::INT FROM trader_master WHERE organization_id = @OrgId AND (@TraderId::BIGINT IS NULL OR trader_id = @TraderId);",
            """
            SELECT t.trader_code, t.business_name, COUNT(l.lot_id)::INT AS lot_cnt,
                   COALESCE(SUM(l.available_bags),0)::INT AS bags,
                   ROUND(COALESCE(SUM(l.available_weight * (u.base_factor_kg / 100.0)),0),3) AS qtl
            FROM trader_master t
            LEFT JOIN lot_master l ON l.organization_id = t.organization_id AND l.trader_id = t.trader_id AND l.is_cancelled = FALSE AND l.available_weight > 0
              AND (@WarehouseId::BIGINT IS NULL OR l.warehouse_id = @WarehouseId)
              AND (@GrainId::BIGINT IS NULL OR l.grain_id = @GrainId)
            LEFT JOIN unit_master u ON u.organization_id = l.organization_id AND u.unit_id = l.unit_id
            WHERE t.organization_id = @OrgId AND (@TraderId::BIGINT IS NULL OR t.trader_id = @TraderId)
            GROUP BY t.trader_id, t.trader_code, t.business_name
            ORDER BY qtl DESC LIMIT @PageSize OFFSET @Offset;
            """,
            d => [S(d,"trader_code"), S(d,"business_name"), I(d,"lot_cnt"), I(d,"bags"), N3(d,"qtl")]),

        "lot-stock" => (
            ["Lot No", "Deposit Date", "Trader", "Grain", "Grade", "Warehouse", "Avail Bags", "Avail Wt", "Unit", "Status"],
            """
            SELECT COUNT(*)::INT FROM lot_master l
            WHERE l.organization_id = @OrgId AND l.is_cancelled = FALSE
              AND (@FromDate::DATE IS NULL OR l.deposit_date >= @FromDate)
              AND (@ToDate::DATE IS NULL OR l.deposit_date <= @ToDate)
              AND (@TraderId::BIGINT IS NULL OR l.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR l.warehouse_id = @WarehouseId)
              AND (@GrainId::BIGINT IS NULL OR l.grain_id = @GrainId);
            """,
            """
            SELECT l.lot_no, l.deposit_date, t.business_name, g.grain_name, l.grade_code, w.warehouse_name, l.available_bags, l.available_weight, u.unit_code, l.lot_status
            FROM lot_master l
            JOIN trader_master t ON t.organization_id = l.organization_id AND t.trader_id = l.trader_id
            JOIN grain_master g ON g.organization_id = l.organization_id AND g.grain_id = l.grain_id
            JOIN warehouse_master w ON w.organization_id = l.organization_id AND w.warehouse_id = l.warehouse_id
            JOIN unit_master u ON u.organization_id = l.organization_id AND u.unit_id = l.unit_id
            WHERE l.organization_id = @OrgId AND l.is_cancelled = FALSE
              AND (@FromDate::DATE IS NULL OR l.deposit_date >= @FromDate)
              AND (@ToDate::DATE IS NULL OR l.deposit_date <= @ToDate)
              AND (@TraderId::BIGINT IS NULL OR l.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR l.warehouse_id = @WarehouseId)
              AND (@GrainId::BIGINT IS NULL OR l.grain_id = @GrainId)
            ORDER BY l.deposit_date DESC, l.lot_id DESC LIMIT @PageSize OFFSET @Offset;
            """,
            d => [S(d,"lot_no"), D(d,"deposit_date"), S(d,"business_name"), S(d,"grain_name"), S(d,"grade_code"), S(d,"warehouse_name"), I(d,"available_bags"), N3(d,"available_weight"), S(d,"unit_code"), S(d,"lot_status")]),

        "godown-stock" => (
            ["Code", "Godown", "Warehouse", "Occupied", "Capacity", "Unit", "Util %"],
            "SELECT COUNT(*)::INT FROM godown_master WHERE organization_id = @OrgId AND (@WarehouseId::BIGINT IS NULL OR warehouse_id = @WarehouseId);",
            """
            SELECT g.godown_code, g.godown_name, w.warehouse_name, g.occupied_capacity, g.total_capacity, u.unit_code,
                   CASE WHEN g.total_capacity > 0 THEN ROUND((g.occupied_capacity / g.total_capacity) * 100.0, 2) ELSE 0 END AS util_pct
            FROM godown_master g
            JOIN warehouse_master w ON w.organization_id = g.organization_id AND w.warehouse_id = g.warehouse_id
            JOIN unit_master u ON u.organization_id = g.organization_id AND u.unit_id = g.capacity_unit_id
            WHERE g.organization_id = @OrgId AND (@WarehouseId::BIGINT IS NULL OR g.warehouse_id = @WarehouseId)
            ORDER BY w.warehouse_name, g.godown_code LIMIT @PageSize OFFSET @Offset;
            """,
            d => [S(d,"godown_code"), S(d,"godown_name"), S(d,"warehouse_name"), N3(d,"occupied_capacity"), N3(d,"total_capacity"), S(d,"unit_code"), N2(d,"util_pct")]),

        "stack-stock" => (
            ["Stack Code", "Godown", "Warehouse", "Curr Bags", "Max Bags", "Curr Wt", "Max Wt", "Status"],
            "SELECT COUNT(*)::INT FROM stack_master WHERE organization_id = @OrgId AND (@WarehouseId::BIGINT IS NULL OR warehouse_id = @WarehouseId);",
            """
            SELECT s.stack_code, g.godown_name, w.warehouse_name, s.current_bags, s.max_bags, s.current_weight, s.max_weight, s.stack_status
            FROM stack_master s
            JOIN godown_master g ON g.organization_id = s.organization_id AND g.godown_id = s.godown_id
            JOIN warehouse_master w ON w.organization_id = s.organization_id AND w.warehouse_id = s.warehouse_id
            WHERE s.organization_id = @OrgId AND (@WarehouseId::BIGINT IS NULL OR s.warehouse_id = @WarehouseId)
            ORDER BY w.warehouse_name, g.godown_name, s.stack_code LIMIT @PageSize OFFSET @Offset;
            """,
            d => [S(d,"stack_code"), S(d,"godown_name"), S(d,"warehouse_name"), I(d,"current_bags"), I(d,"max_bags"), N3(d,"current_weight"), N3(d,"max_weight"), S(d,"stack_status")]),

        "grain-stock" => (
            ["Grain Code", "Grain Name", "Lots", "Total Bags", "Stock (Qtl)"],
            "SELECT COUNT(*)::INT FROM grain_master WHERE organization_id = @OrgId AND (@GrainId::BIGINT IS NULL OR grain_id = @GrainId);",
            """
            SELECT g.grain_code, g.grain_name, COUNT(l.lot_id)::INT AS lot_cnt,
                   COALESCE(SUM(l.available_bags),0)::INT AS bags,
                   ROUND(COALESCE(SUM(l.available_weight * (u.base_factor_kg / 100.0)),0),3) AS qtl
            FROM grain_master g
            LEFT JOIN lot_master l ON l.organization_id = g.organization_id AND l.grain_id = g.grain_id AND l.is_cancelled = FALSE AND l.available_weight > 0
              AND (@WarehouseId::BIGINT IS NULL OR l.warehouse_id = @WarehouseId)
              AND (@TraderId::BIGINT IS NULL OR l.trader_id = @TraderId)
            LEFT JOIN unit_master u ON u.organization_id = l.organization_id AND u.unit_id = l.unit_id
            WHERE g.organization_id = @OrgId AND (@GrainId::BIGINT IS NULL OR g.grain_id = @GrainId)
            GROUP BY g.grain_id, g.grain_code, g.grain_name
            ORDER BY qtl DESC LIMIT @PageSize OFFSET @Offset;
            """,
            d => [S(d,"grain_code"), S(d,"grain_name"), I(d,"lot_cnt"), I(d,"bags"), N3(d,"qtl")]),

        "receipt-register" => (
            ["Receipt No", "Date", "Trader", "Warehouse", "Type", "Lots", "Bags", "Weight", "Status"],
            """
            SELECT COUNT(*)::INT FROM warehouse_receipt wr
            WHERE wr.organization_id = @OrgId
              AND (@FromDate::DATE IS NULL OR wr.receipt_date >= @FromDate)
              AND (@ToDate::DATE IS NULL OR wr.receipt_date <= @ToDate)
              AND (@TraderId::BIGINT IS NULL OR wr.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR wr.warehouse_id = @WarehouseId);
            """,
            """
            SELECT wr.receipt_no, wr.receipt_date, t.business_name, w.warehouse_name, wr.receipt_type, wr.total_lots, wr.total_bags, wr.total_weight, wr.receipt_status
            FROM warehouse_receipt wr
            JOIN trader_master t ON t.organization_id = wr.organization_id AND t.trader_id = wr.trader_id
            JOIN warehouse_master w ON w.organization_id = wr.organization_id AND w.warehouse_id = wr.warehouse_id
            WHERE wr.organization_id = @OrgId
              AND (@FromDate::DATE IS NULL OR wr.receipt_date >= @FromDate)
              AND (@ToDate::DATE IS NULL OR wr.receipt_date <= @ToDate)
              AND (@TraderId::BIGINT IS NULL OR wr.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR wr.warehouse_id = @WarehouseId)
            ORDER BY wr.receipt_date DESC, wr.receipt_id DESC LIMIT @PageSize OFFSET @Offset;
            """,
            d => [S(d,"receipt_no"), D(d,"receipt_date"), S(d,"business_name"), S(d,"warehouse_name"), S(d,"receipt_type"), I(d,"total_lots"), I(d,"total_bags"), N3(d,"total_weight"), S(d,"receipt_status")]),

        "stock-ledger" => (
            ["Entry No", "Date", "Lot", "Grain", "Stack", "Source", "Type", "Wt In", "Wt Out", "Balance"],
            """
            SELECT COUNT(*)::INT FROM stock_ledger sl
            WHERE sl.organization_id = @OrgId
              AND (@FromDate::DATE IS NULL OR (sl.movement_date AT TIME ZONE 'Asia/Kolkata')::DATE >= @FromDate)
              AND (@ToDate::DATE IS NULL OR (sl.movement_date AT TIME ZONE 'Asia/Kolkata')::DATE <= @ToDate)
              AND (@TraderId::BIGINT IS NULL OR sl.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR sl.warehouse_id = @WarehouseId)
              AND (@GrainId::BIGINT IS NULL OR sl.grain_id = @GrainId);
            """,
            """
            SELECT sl.entry_no, sl.movement_date, l.lot_no, g.grain_name, s.stack_code, sl.source_type, sl.movement_type, sl.weight_in, sl.weight_out, sl.balance_weight
            FROM stock_ledger sl
            JOIN lot_master l ON l.organization_id = sl.organization_id AND l.lot_id = sl.lot_id
            JOIN grain_master g ON g.organization_id = sl.organization_id AND g.grain_id = sl.grain_id
            JOIN stack_master s ON s.organization_id = sl.organization_id AND s.stack_id = sl.stack_id
            WHERE sl.organization_id = @OrgId
              AND (@FromDate::DATE IS NULL OR (sl.movement_date AT TIME ZONE 'Asia/Kolkata')::DATE >= @FromDate)
              AND (@ToDate::DATE IS NULL OR (sl.movement_date AT TIME ZONE 'Asia/Kolkata')::DATE <= @ToDate)
              AND (@TraderId::BIGINT IS NULL OR sl.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR sl.warehouse_id = @WarehouseId)
              AND (@GrainId::BIGINT IS NULL OR sl.grain_id = @GrainId)
            ORDER BY sl.movement_date DESC, sl.stock_ledger_id DESC LIMIT @PageSize OFFSET @Offset;
            """,
            d => [S(d,"entry_no"), D(d,"movement_date"), S(d,"lot_no"), S(d,"grain_name"), S(d,"stack_code"), S(d,"source_type"), S(d,"movement_type"), N3(d,"weight_in"), N3(d,"weight_out"), N3(d,"balance_weight")]),

        "storage-charges" => (
            ["Charge No", "Trader", "Lot", "Type", "From", "To", "Total", "Paid", "Balance", "Status"],
            """
            SELECT COUNT(*)::INT FROM storage_charges c
            WHERE c.organization_id = @OrgId
              AND (@FromDate::DATE IS NULL OR c.billing_from >= @FromDate)
              AND (@ToDate::DATE IS NULL OR c.billing_to <= @ToDate)
              AND (@TraderId::BIGINT IS NULL OR c.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR c.warehouse_id = @WarehouseId);
            """,
            """
            SELECT c.charge_no, t.business_name, l.lot_no, c.charge_type, c.billing_from, c.billing_to, c.total_amount, c.paid_amount, c.balance_amount, c.charge_status
            FROM storage_charges c
            JOIN trader_master t ON t.organization_id = c.organization_id AND t.trader_id = c.trader_id
            JOIN lot_master l ON l.organization_id = c.organization_id AND l.lot_id = c.lot_id
            WHERE c.organization_id = @OrgId
              AND (@FromDate::DATE IS NULL OR c.billing_from >= @FromDate)
              AND (@ToDate::DATE IS NULL OR c.billing_to <= @ToDate)
              AND (@TraderId::BIGINT IS NULL OR c.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR c.warehouse_id = @WarehouseId)
            ORDER BY c.billing_to DESC, c.charge_id DESC LIMIT @PageSize OFFSET @Offset;
            """,
            d => [S(d,"charge_no"), S(d,"business_name"), S(d,"lot_no"), S(d,"charge_type"), D(d,"billing_from"), D(d,"billing_to"), N2(d,"total_amount"), N2(d,"paid_amount"), N2(d,"balance_amount"), S(d,"charge_status")]),

        "payment-register" => (
            ["Payment No", "Date", "Trader", "Warehouse", "Mode", "Reference", "Amount", "Status"],
            """
            SELECT COUNT(*)::INT FROM payment_transaction p
            WHERE p.organization_id = @OrgId
              AND (@FromDate::DATE IS NULL OR p.payment_date >= @FromDate)
              AND (@ToDate::DATE IS NULL OR p.payment_date <= @ToDate)
              AND (@TraderId::BIGINT IS NULL OR p.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR p.warehouse_id = @WarehouseId);
            """,
            """
            SELECT p.payment_no, p.payment_date, t.business_name, w.warehouse_name, p.payment_mode, p.reference_no, p.payment_amount, p.payment_status
            FROM payment_transaction p
            JOIN trader_master t ON t.organization_id = p.organization_id AND t.trader_id = p.trader_id
            JOIN warehouse_master w ON w.organization_id = p.organization_id AND w.warehouse_id = p.warehouse_id
            WHERE p.organization_id = @OrgId
              AND (@FromDate::DATE IS NULL OR p.payment_date >= @FromDate)
              AND (@ToDate::DATE IS NULL OR p.payment_date <= @ToDate)
              AND (@TraderId::BIGINT IS NULL OR p.trader_id = @TraderId)
              AND (@WarehouseId::BIGINT IS NULL OR p.warehouse_id = @WarehouseId)
            ORDER BY p.payment_date DESC, p.payment_id DESC LIMIT @PageSize OFFSET @Offset;
            """,
            d => [S(d,"payment_no"), D(d,"payment_date"), S(d,"business_name"), S(d,"warehouse_name"), S(d,"payment_mode"), S(d,"reference_no"), N2(d,"payment_amount"), S(d,"payment_status")]),

        _ => (
            ["Trader Code", "Trader Name", "Total Billed", "Total Paid", "Outstanding", "Open Bills"],
            "SELECT COUNT(*)::INT FROM trader_master WHERE organization_id = @OrgId AND (@TraderId::BIGINT IS NULL OR trader_id = @TraderId);",
            """
            SELECT t.trader_code, t.business_name,
                   COALESCE(SUM(CASE WHEN c.is_cancelled = FALSE THEN c.total_amount ELSE 0 END),0) AS billed,
                   COALESCE(SUM(CASE WHEN c.is_cancelled = FALSE THEN c.paid_amount ELSE 0 END),0) AS paid,
                   t.current_balance AS outstanding,
                   COUNT(CASE WHEN c.is_cancelled = FALSE AND c.balance_amount > 0 THEN 1 END)::INT AS open_bills
            FROM trader_master t
            LEFT JOIN storage_charges c ON c.organization_id = t.organization_id AND c.trader_id = t.trader_id
            WHERE t.organization_id = @OrgId AND (@TraderId::BIGINT IS NULL OR t.trader_id = @TraderId)
            GROUP BY t.trader_id, t.trader_code, t.business_name, t.current_balance
            ORDER BY t.current_balance DESC, t.business_name ASC LIMIT @PageSize OFFSET @Offset;
            """,
            d => [S(d,"trader_code"), S(d,"business_name"), N2(d,"billed"), N2(d,"paid"), N2(d,"outstanding"), I(d,"open_bills")])
    };

    private static string BuildFilterSummary(ReportFilterDto f)
    {
        var parts = new List<string>();
        if (f.FromDate.HasValue) parts.Add($"From: {f.FromDate:yyyy-MM-dd}");
        if (f.ToDate.HasValue) parts.Add($"To: {f.ToDate:yyyy-MM-dd}");
        if (f.TraderId.HasValue) parts.Add($"TraderId: {f.TraderId}");
        if (f.WarehouseId.HasValue) parts.Add($"WarehouseId: {f.WarehouseId}");
        if (f.GrainId.HasValue) parts.Add($"GrainId: {f.GrainId}");
        return parts.Count > 0 ? string.Join(" | ", parts) : "All records";
    }

    private static string S(IDictionary<string, object> d, string k) =>
        d.TryGetValue(k, out var v) && v is not null ? Convert.ToString(v, CultureInfo.InvariantCulture) ?? "" : "";

    private static string I(IDictionary<string, object> d, string k) =>
        d.TryGetValue(k, out var v) && v is not null ? Convert.ToInt64(v, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) : "0";

    private static string N2(IDictionary<string, object> d, string k) =>
        d.TryGetValue(k, out var v) && v is not null ? Convert.ToDecimal(v, CultureInfo.InvariantCulture).ToString("0.00", CultureInfo.InvariantCulture) : "0.00";

    private static string N3(IDictionary<string, object> d, string k) =>
        d.TryGetValue(k, out var v) && v is not null ? Convert.ToDecimal(v, CultureInfo.InvariantCulture).ToString("0.000", CultureInfo.InvariantCulture) : "0.000";

    private static string D(IDictionary<string, object> d, string k)
    {
        if (!d.TryGetValue(k, out var v) || v is null) return "";
        return v switch
        {
            DateOnly dd => dd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateTime dt => dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateTimeOffset dto => dto.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            _ => Convert.ToString(v, CultureInfo.InvariantCulture) ?? ""
        };
    }
}
