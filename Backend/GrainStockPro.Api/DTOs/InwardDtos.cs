using System.ComponentModel.DataAnnotations;

namespace GrainStockPro.Api.DTOs;

public sealed class InwardWeighmentDto
{
    public long WeighmentId { get; init; }
    public string SlipNo { get; init; } = string.Empty;
    public long InwardId { get; init; }
    public string WeighmentStage { get; init; } = "NET_FINAL";
    public string? WeighbridgeName { get; init; }
    public string? WeighbridgeTicketNo { get; init; }
    public decimal GrossWeight { get; init; }
    public decimal TareWeight { get; init; }
    public int BagCount { get; init; }
    public decimal GunnyTareWeight { get; init; }
    public decimal MoistureDeductionWeight { get; init; }
    public decimal OtherDeductionWeight { get; init; }
    public decimal NetWeight { get; init; }
    public long UnitId { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public DateTimeOffset WeighedOn { get; init; }
    public string? Remarks { get; init; }
    public bool IsCancelled { get; init; }
}

public sealed class SaveInwardWeighmentRequestDto
{
    [Required, RegularExpression("^(GROSS|TARE|NET_FINAL|REWEIGH)$")]
    public string WeighmentStage { get; init; } = "NET_FINAL";

    [MaxLength(120)]
    public string? WeighbridgeName { get; init; }

    [MaxLength(60)]
    public string? WeighbridgeTicketNo { get; init; }

    [Range(0, 1000000)]
    public decimal GrossWeight { get; init; }

    [Range(0, 1000000)]
    public decimal TareWeight { get; init; }

    [Range(0, 1000000)]
    public int BagCount { get; init; }

    [Range(0, 100000)]
    public decimal GunnyTareWeight { get; init; }

    [Range(0, 100000)]
    public decimal MoistureDeductionWeight { get; init; }

    [Range(0, 100000)]
    public decimal OtherDeductionWeight { get; init; }

    [MaxLength(500)]
    public string? Remarks { get; init; }
}

public sealed class InwardDto
{
    public long InwardId { get; init; }
    public long OrganizationId { get; init; }
    public string InwardNo { get; init; } = string.Empty;
    public DateOnly InwardDate { get; init; }
    public long WarehouseId { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public long TraderId { get; init; }
    public string TraderName { get; init; } = string.Empty;
    public long GrainId { get; init; }
    public string GrainName { get; init; } = string.Empty;
    public long UnitId { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public string VehicleNo { get; init; } = string.Empty;
    public string? VehicleType { get; init; }
    public string? DriverName { get; init; }
    public string? DriverMobile { get; init; }
    public string? ChallanNo { get; init; }
    public DateOnly? ChallanDate { get; init; }
    public string? MandiReceiptNo { get; init; }
    public int DeclaredBags { get; init; }
    public decimal DeclaredWeight { get; init; }
    public decimal GrossWeight { get; init; }
    public decimal TareWeight { get; init; }
    public int ActualBags { get; init; }
    public decimal ActualNetWeight { get; init; }
    public DateTimeOffset? GateInTime { get; init; }
    public DateTimeOffset? GateOutTime { get; init; }
    public string? Remarks { get; init; }
    public string InwardStatus { get; init; } = "DRAFT";
    public string ApprovalStatus { get; init; } = "DRAFT";
    public bool IsCancelled { get; init; }
    public string? CancellationReason { get; init; }
    public bool ReadyForLotCreation { get; init; }
    public int WeighmentCount { get; init; }
    public int LotCount { get; init; }
    public decimal LottedWeight { get; init; }
    public decimal RemainingWeightForLots { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
    public DateTimeOffset? ModifiedOn { get; init; }
    public IReadOnlyList<InwardWeighmentDto> Weighments { get; init; } = [];
}

public sealed class SaveInwardRequestDto
{
    public DateOnly InwardDate { get; init; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateTimeOffset? GateInTime { get; init; }

    [Range(1, long.MaxValue)]
    public long WarehouseId { get; init; }

    [Range(1, long.MaxValue)]
    public long TraderId { get; init; }

    [Range(1, long.MaxValue)]
    public long GrainId { get; init; }

    [Range(1, long.MaxValue)]
    public long UnitId { get; init; }

    [Required, MaxLength(30)]
    public string VehicleNo { get; init; } = string.Empty;

    [MaxLength(40)]
    public string? VehicleType { get; init; }

    [MaxLength(120)]
    public string? DriverName { get; init; }

    [MaxLength(20)]
    public string? DriverMobile { get; init; }

    [MaxLength(50)]
    public string? ChallanNo { get; init; }

    public DateOnly? ChallanDate { get; init; }

    [MaxLength(50)]
    public string? MandiReceiptNo { get; init; }

    [Range(0, 1000000)]
    public int DeclaredBags { get; init; }

    [Range(0, 1000000)]
    public decimal DeclaredWeight { get; init; }

    [Range(0, 1000000)]
    public decimal GrossWeight { get; init; }

    [Range(0, 1000000)]
    public decimal TareWeight { get; init; }

    [Range(0, 1000000)]
    public int BagCount { get; init; }

    [MaxLength(500)]
    public string? Remarks { get; init; }

    [MaxLength(100)]
    public string? IdempotencyKey { get; init; }

    /// <summary>
    /// If true, submits the inward entry (InwardStatus = 'WEIGHED', ApprovalStatus = 'PENDING')
    /// making it immediately available for Lot Creation. If false, saves as DRAFT.
    /// </summary>
    public bool Submit { get; init; }

    /// <summary>
    /// Optional multiple weighment slips. If omitted, a NET_FINAL slip is generated from header Gross/Tare/BagCount.
    /// </summary>
    public IReadOnlyList<SaveInwardWeighmentRequestDto> Weighments { get; init; } = [];
}

public sealed class CancelInwardRequestDto
{
    [Required, MinLength(5), MaxLength(500)]
    public string Reason { get; init; } = string.Empty;
}

public sealed class InwardFilterDto
{
    public string? Search { get; init; }
    public long? TraderId { get; init; }
    public long? WarehouseId { get; init; }
    public string? VehicleNo { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public string? Status { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}
