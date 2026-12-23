namespace GrainStockPro.Api.DTOs;

public sealed class DashboardSummaryDto
{
    public int TotalTraders { get; init; }
    public int TotalWarehouses { get; init; }
    public decimal TotalGrainStockQuintals { get; init; }
    public decimal TodaysInwardQuintals { get; init; }
    public decimal TodaysOutwardQuintals { get; init; }
    public int ActiveLots { get; init; }
    public int PendingWarehouseReceipts { get; init; }
    public decimal OutstandingStorageCharges { get; init; }
    public DateTimeOffset GeneratedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}

public sealed class CommodityStockChartItemDto
{
    public string GrainName { get; init; } = string.Empty;
    public decimal StockQuintals { get; init; }
    public int LotCount { get; init; }
}

public sealed class MonthlyFlowChartItemDto
{
    public string MonthLabel { get; init; } = string.Empty;
    public decimal InwardQuintals { get; init; }
    public decimal OutwardQuintals { get; init; }
}

public sealed class WarehouseCapacityChartItemDto
{
    public string WarehouseName { get; init; } = string.Empty;
    public decimal OccupiedQuintals { get; init; }
    public decimal TotalCapacityQuintals { get; init; }
    public decimal UtilizationPct { get; init; }
}

public sealed class DashboardChartsDto
{
    public IReadOnlyList<CommodityStockChartItemDto> StockByCommodity { get; init; } = [];
    public IReadOnlyList<MonthlyFlowChartItemDto> MonthlyFlow { get; init; } = [];
    public IReadOnlyList<WarehouseCapacityChartItemDto> WarehouseCapacity { get; init; } = [];
}

public sealed class DashboardOverviewDto
{
    public DashboardSummaryDto Summary { get; init; } = new();
    public DashboardChartsDto Charts { get; init; } = new();
}
