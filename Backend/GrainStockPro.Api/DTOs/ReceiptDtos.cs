using System.ComponentModel.DataAnnotations;

namespace GrainStockPro.Api.DTOs;

public sealed class ReceiptDetailDto
{
    public long ReceiptDetailId { get; init; }
    public long LotId { get; init; }
    public string LotNo { get; init; } = string.Empty;
    public long GrainId { get; init; }
    public string GrainName { get; init; } = string.Empty;
    public long UnitId { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public string GradeCode { get; init; } = string.Empty;
    public decimal MoisturePct { get; init; }
    public decimal? ForeignMatterPct { get; init; }
    public decimal? DamagedGrainPct { get; init; }
    public string? GodownAndStack { get; init; }
    public int ReceiptBags { get; init; }
    public decimal ReceiptWeight { get; init; }
    public decimal QuantityQuintals { get; init; }
    public int ReleasedBags { get; init; }
    public decimal ReleasedWeight { get; init; }
    public decimal StorageRatePerUnit { get; init; }
    public decimal AssessedValue { get; init; }
    public string LineStatus { get; init; } = "ACTIVE";
}

public sealed class ReceiptAuditDto
{
    public long AuditId { get; init; }
    public string ActionType { get; init; } = string.Empty;
    public string? PreviousStatus { get; init; }
    public string? NewStatus { get; init; }
    public string? ActionRemarks { get; init; }
    public string? PerformedByName { get; init; }
    public DateTimeOffset PerformedOn { get; init; }
}

public sealed class WarehouseReceiptDto
{
    public long ReceiptId { get; init; }
    public long OrganizationId { get; init; }
    public string OrganizationName { get; init; } = string.Empty;
    public string? OrganizationGstin { get; init; }
    public string ReceiptNo { get; init; } = string.Empty;
    public DateOnly ReceiptDate { get; init; }
    public string ReceiptType { get; init; } = "NON_NEGOTIABLE";
    public long WarehouseId { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public string? WarehouseAddress { get; init; }
    public string? WdraRegNo { get; init; }
    public long TraderId { get; init; }
    public string TraderName { get; init; } = string.Empty;
    public string TraderMobile { get; init; } = string.Empty;
    public DateOnly ValidFrom { get; init; }
    public DateOnly? ValidUntil { get; init; }
    public int TotalLots { get; init; }
    public int TotalBags { get; init; }
    public decimal TotalWeight { get; init; }
    public decimal TotalQuantityQuintals { get; init; }
    public long UnitId { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public decimal DeclaredValue { get; init; }
    public decimal InsuredValue { get; init; }
    public string? InsurancePolicyNo { get; init; }
    public string PledgeStatus { get; init; } = "UNPLEDGED";
    public string? PledgedBankName { get; init; }
    public string? Remarks { get; init; }
    public string ReceiptStatus { get; init; } = "ISSUED";
    public string ApprovalStatus { get; init; } = "APPROVED";
    public bool IsCancelled { get; init; }
    public string? CancellationReason { get; init; }
    public DateTimeOffset? CancelledOn { get; init; }
    public string? LotSummary { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
    public IReadOnlyList<ReceiptDetailDto> Details { get; init; } = [];
    public IReadOnlyList<ReceiptAuditDto> AuditHistory { get; init; } = [];
}

public sealed class CreateReceiptLotItemDto
{
    [Range(1, long.MaxValue)]
    public long LotId { get; init; }

    [Range(0, 1000000)]
    public int? ExpectedBags { get; init; }

    [Range(0.001, 1000000)]
    public decimal? ExpectedWeight { get; init; }
}

public sealed class CreateWarehouseReceiptRequestDto
{
    public DateOnly ReceiptDate { get; init; } = DateOnly.FromDateTime(DateTime.UtcNow);

    [Required, RegularExpression("^(NEGOTIABLE|NON_NEGOTIABLE|ELECTRONIC)$")]
    public string ReceiptType { get; init; } = "NON_NEGOTIABLE";

    public DateOnly? ValidUntil { get; init; }

    [Range(0, 1000000000)]
    public decimal InsuredValue { get; init; }

    [MaxLength(80)]
    public string? InsurancePolicyNo { get; init; }

    [MaxLength(500)]
    public string? Remarks { get; init; }

    [MaxLength(100)]
    public string? IdempotencyKey { get; init; }

    [Required, MinLength(1)]
    public IReadOnlyList<CreateReceiptLotItemDto> Lots { get; init; } = [];
}

public sealed class ReceiptCancellationRequestDto
{
    [Required, MinLength(5), MaxLength(500)]
    public string Reason { get; init; } = string.Empty;
}

public sealed class ReceiptApprovalDecisionDto
{
    [MaxLength(500)]
    public string? Remarks { get; init; }
}

public sealed class ReceiptFilterDto
{
    public string? Search { get; init; }
    public long? TraderId { get; init; }
    public long? WarehouseId { get; init; }
    public string? Status { get; init; }
    public string? ApprovalStatus { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}

public sealed class EligibleLotForReceiptDto
{
    public long LotId { get; init; }
    public string LotNo { get; init; } = string.Empty;
    public long TraderId { get; init; }
    public string TraderName { get; init; } = string.Empty;
    public long WarehouseId { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public string GrainName { get; init; } = string.Empty;
    public string GradeCode { get; init; } = string.Empty;
    public decimal MoisturePct { get; init; }
    public int AvailableBags { get; init; }
    public decimal AvailableWeight { get; init; }
    public decimal QuantityQuintals { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public decimal MonthlyStorageRate { get; init; }
    public decimal DeclaredRatePerUnit { get; init; }
    public string? GodownAndStack { get; init; }
}
