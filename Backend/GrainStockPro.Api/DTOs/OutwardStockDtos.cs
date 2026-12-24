using System.ComponentModel.DataAnnotations;

namespace GrainStockPro.Api.DTOs;

// =============================================================================
// STOCK MANAGEMENT & LEDGER DTOs
// =============================================================================
public sealed class StockSummaryItemDto
{
    public string GroupKey { get; init; } = string.Empty;
    public string GroupName { get; init; } = string.Empty;
    public string? SecondaryInfo { get; init; }
    public string? LocationInfo { get; init; }
    public int LotCount { get; init; }
    public int TotalBags { get; init; }
    public decimal AvailableWeight { get; init; }
    public decimal QuantityQuintals { get; init; }
    public decimal? CapacityQuintals { get; init; }
    public decimal? UtilizationPct { get; init; }
    public string? Status { get; init; }
}

public sealed class StockSummaryFilterDto
{
    /// <summary>trader | lot | warehouse | godown | stack</summary>
    public string GroupBy { get; init; } = "lot";
    public long? TraderId { get; init; }
    public long? WarehouseId { get; init; }
    public long? GodownId { get; init; }
    public long? GrainId { get; init; }
}

public sealed class StockLedgerEntryDto
{
    public long StockLedgerId { get; init; }
    public string EntryNo { get; init; } = string.Empty;
    public DateTimeOffset MovementDate { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public string GodownName { get; init; } = string.Empty;
    public string StackCode { get; init; } = string.Empty;
    public string TraderName { get; init; } = string.Empty;
    public string GrainName { get; init; } = string.Empty;
    public string LotNo { get; init; } = string.Empty;
    public string UnitCode { get; init; } = string.Empty;
    public string SourceType { get; init; } = string.Empty;
    public long SourceId { get; init; }
    public string MovementType { get; init; } = string.Empty;
    public int BagsIn { get; init; }
    public int BagsOut { get; init; }
    public decimal WeightIn { get; init; }
    public decimal WeightOut { get; init; }
    public int BalanceBags { get; init; }
    public decimal BalanceWeight { get; init; }
    public string? Remarks { get; init; }
    public string? CreatedByName { get; init; }
}

public sealed class StockLedgerFilterDto
{
    public long? TraderId { get; init; }
    public long? LotId { get; init; }
    public long? WarehouseId { get; init; }
    public long? GodownId { get; init; }
    public long? StackId { get; init; }
    public string? SourceType { get; init; }
    public string? MovementType { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 15;
}

// =============================================================================
// OUTWARD & GATE PASS DTOs
// =============================================================================
public sealed class OutwardDetailDto
{
    public long OutwardDetailId { get; init; }
    public long LotId { get; init; }
    public string LotNo { get; init; } = string.Empty;
    public long AllocationId { get; init; }
    public long WarehouseId { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public long GodownId { get; init; }
    public string GodownName { get; init; } = string.Empty;
    public long StackId { get; init; }
    public string StackCode { get; init; } = string.Empty;
    public string GrainName { get; init; } = string.Empty;
    public string UnitCode { get; init; } = string.Empty;
    public int RequestedBags { get; init; }
    public int ReleasedBags { get; init; }
    public decimal RequestedWeight { get; init; }
    public decimal ReleasedWeight { get; init; }
    public decimal ShrinkageWeight { get; init; }
    public string LineStatus { get; init; } = "ACTIVE";
}

public sealed class GatePassDto
{
    public long GatePassId { get; init; }
    public string GatePassNo { get; init; } = string.Empty;
    public string GatePassType { get; init; } = "OUTWARD";
    public long? OutwardId { get; init; }
    public string? OutwardNo { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public string? WarehouseAddress { get; init; }
    public string? TraderName { get; init; }
    public string VehicleNo { get; init; } = string.Empty;
    public string? DriverName { get; init; }
    public string? DriverMobile { get; init; }
    public int TotalBags { get; init; }
    public decimal TotalWeight { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public DateTimeOffset IssuedOn { get; init; }
    public DateTimeOffset? ValidUntil { get; init; }
    public string? SecurityGuardName { get; init; }
    public string GatePassStatus { get; init; } = "ISSUED";
    public bool IsCancelled { get; init; }
}

public sealed class OutwardDto
{
    public long OutwardId { get; init; }
    public long OrganizationId { get; init; }
    public string OrganizationName { get; init; } = string.Empty;
    public string OutwardNo { get; init; } = string.Empty;
    public DateOnly OutwardDate { get; init; }
    public long WarehouseId { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public string? WarehouseAddress { get; init; }
    public long TraderId { get; init; }
    public string TraderName { get; init; } = string.Empty;
    public string? TraderMobile { get; init; }
    public long? ReceiptId { get; init; }
    public string? ReceiptNo { get; init; }
    public string ReleaseType { get; init; } = "PARTIAL";
    public string? DeliveryOrderNo { get; init; }
    public string? AuthorizedPerson { get; init; }
    public string VehicleNo { get; init; } = string.Empty;
    public string? DriverName { get; init; }
    public string? DriverMobile { get; init; }
    public int TotalBags { get; init; }
    public decimal TotalGrossWeight { get; init; }
    public decimal TotalTareWeight { get; init; }
    public decimal TotalNetWeight { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public string? Remarks { get; init; }
    public string OutwardStatus { get; init; } = "PENDING_APPROVAL";
    public string ApprovalStatus { get; init; } = "PENDING";
    public bool IsCancelled { get; init; }
    public string? CancellationReason { get; init; }
    public string? LotSummary { get; init; }
    public string? GatePassNo { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
    public IReadOnlyList<OutwardDetailDto> Details { get; init; } = [];
    public GatePassDto? GatePass { get; init; }
}

public sealed class CreateOutwardLineDto
{
    [Range(1, long.MaxValue)]
    public long LotId { get; init; }

    [Range(1, long.MaxValue)]
    public long AllocationId { get; init; }

    [Range(0, 1000000)]
    public int RequestedBags { get; init; }

    [Range(0.001, 1000000)]
    public decimal RequestedWeight { get; init; }
}

public sealed class CreateOutwardRequestDto
{
    public DateOnly OutwardDate { get; init; } = DateOnly.FromDateTime(DateTime.UtcNow);

    [Range(1, long.MaxValue)]
    public long TraderId { get; init; }

    [Range(1, long.MaxValue)]
    public long WarehouseId { get; init; }

    public long? ReceiptId { get; init; }

    [MaxLength(50)]
    public string? DeliveryOrderNo { get; init; }

    [MaxLength(150)]
    public string? AuthorizedPerson { get; init; }

    [Required, MaxLength(30)]
    public string VehicleNo { get; init; } = string.Empty;

    [MaxLength(120)]
    public string? DriverName { get; init; }

    [MaxLength(20)]
    public string? DriverMobile { get; init; }

    [MaxLength(500)]
    public string? Remarks { get; init; }

    [MaxLength(100)]
    public string? IdempotencyKey { get; init; }

    [Required, MinLength(1)]
    public IReadOnlyList<CreateOutwardLineDto> Lines { get; init; } = [];
}

public sealed class GenerateGatePassRequestDto
{
    [MaxLength(120)]
    public string? SecurityGuardName { get; init; }

    [MaxLength(500)]
    public string? Remarks { get; init; }
}

public sealed class CancelOutwardRequestDto
{
    [Required, MinLength(5), MaxLength(500)]
    public string Reason { get; init; } = string.Empty;
}

public sealed class OutwardFilterDto
{
    public string? Search { get; init; }
    public long? TraderId { get; init; }
    public long? WarehouseId { get; init; }
    public string? Status { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}

public sealed class AvailableLotAllocationDto
{
    public long LotId { get; init; }
    public string LotNo { get; init; } = string.Empty;
    public long AllocationId { get; init; }
    public long WarehouseId { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public long GodownId { get; init; }
    public string GodownName { get; init; } = string.Empty;
    public long StackId { get; init; }
    public string StackCode { get; init; } = string.Empty;
    public string StackName { get; init; } = string.Empty;
    public string GrainName { get; init; } = string.Empty;
    public string UnitCode { get; init; } = string.Empty;
    public int AvailableBags { get; init; }
    public decimal AvailableWeight { get; init; }
}

// =============================================================================
// STACK TRANSFER DTOs (Business Rule 9: Zero Net Warehouse Stock Change)
// =============================================================================
public sealed class CreateStackTransferRequestDto
{
    public DateOnly TransferDate { get; init; } = DateOnly.FromDateTime(DateTime.UtcNow);

    [Range(1, long.MaxValue)]
    public long FromAllocationId { get; init; }

    [Range(1, long.MaxValue)]
    public long ToGodownId { get; init; }

    [Range(1, long.MaxValue)]
    public long ToStackId { get; init; }

    [Range(0, 1000000)]
    public int TransferBags { get; init; }

    [Range(0.001, 1000000)]
    public decimal TransferWeight { get; init; }

    [Required, MinLength(5), MaxLength(500)]
    public string Reason { get; init; } = string.Empty;
}

public sealed class StackTransferDto
{
    public long TransferId { get; init; }
    public string TransferNo { get; init; } = string.Empty;
    public DateOnly TransferDate { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public string TraderName { get; init; } = string.Empty;
    public string GrainName { get; init; } = string.Empty;
    public string LotNo { get; init; } = string.Empty;
    public string FromGodownName { get; init; } = string.Empty;
    public string FromStackCode { get; init; } = string.Empty;
    public string ToGodownName { get; init; } = string.Empty;
    public string ToStackCode { get; init; } = string.Empty;
    public int TransferBags { get; init; }
    public decimal TransferWeight { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
    public string TransferStatus { get; init; } = "COMPLETED";
    public string? CreatedByName { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
}
