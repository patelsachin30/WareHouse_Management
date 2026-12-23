using System.ComponentModel.DataAnnotations;

namespace GrainStockPro.Api.DTOs;

// =============================================================================
// QUALITY INSPECTION DTOs
// =============================================================================
public sealed class QualityTestDto
{
    public long QualityTestId { get; init; }
    public long OrganizationId { get; init; }
    public string TestNo { get; init; } = string.Empty;
    public long InwardId { get; init; }
    public string InwardNo { get; init; } = string.Empty;
    public long? LotId { get; init; }
    public string? LotNo { get; init; }
    public long GrainId { get; init; }
    public string GrainName { get; init; } = string.Empty;
    public long UnitId { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public string? SampleCode { get; init; }
    public decimal SampleWeight { get; init; }
    public decimal MoisturePct { get; init; }
    public decimal ForeignMatterPct { get; init; }
    public decimal DamagedGrainPct { get; init; }
    public decimal BrokenGrainPct { get; init; }
    public decimal WeevilledGrainPct { get; init; }
    public decimal ShrivelledPct { get; init; }
    public decimal? OilContentPct { get; init; }
    public string OdourStatus { get; init; } = "NORMAL";
    public bool LiveInfestation { get; init; }
    public string GradeCode { get; init; } = "FAQ";
    public string TestResult { get; init; } = "PASS";
    public string? InspectorName { get; init; }
    public DateTimeOffset TestedOn { get; init; }
    public string? Remarks { get; init; }
    public string ApprovalStatus { get; init; } = "APPROVED";
    public bool IsCancelled { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
}

public sealed class SaveQualityTestRequestDto
{
    [Range(1, long.MaxValue)]
    public long InwardId { get; init; }

    public long? LotId { get; init; }

    [MaxLength(50)]
    public string? SampleCode { get; init; }

    [Range(0, 1000)]
    public decimal SampleWeight { get; init; }

    [Range(0, 100)]
    public decimal MoisturePct { get; init; }

    [Range(0, 100)]
    public decimal ForeignMatterPct { get; init; }

    [Range(0, 100)]
    public decimal DamagedGrainPct { get; init; }

    [Range(0, 100)]
    public decimal BrokenGrainPct { get; init; }

    [Range(0, 100)]
    public decimal WeevilledGrainPct { get; init; }

    [Range(0, 100)]
    public decimal ShrivelledPct { get; init; }

    [Range(0, 100)]
    public decimal? OilContentPct { get; init; }

    [Required, RegularExpression("^(NORMAL|MUSTY|SOUR|CHEMICAL|INFESTED)$")]
    public string OdourStatus { get; init; } = "NORMAL";

    public bool LiveInfestation { get; init; }

    [Required, RegularExpression("^(FAQ|GRADE_A|GRADE_B|GRADE_C|NON_FAQ|REJECTED)$")]
    public string GradeCode { get; init; } = "FAQ";

    [Required, RegularExpression("^(PASS|CONDITIONAL_PASS|FAIL)$")]
    public string TestResult { get; init; } = "PASS";

    [Required, MaxLength(150)]
    public string InspectorName { get; init; } = string.Empty;

    public DateTimeOffset InspectionDate { get; init; } = DateTimeOffset.UtcNow;

    [MaxLength(500)]
    public string? Remarks { get; init; }
}

public sealed class QualityTestFilterDto
{
    public long? InwardId { get; init; }
    public long? LotId { get; init; }
    public long? GrainId { get; init; }
    public string? GradeCode { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}

// =============================================================================
// LOT MANAGEMENT & ALLOCATION DTOs
// =============================================================================
public sealed class LotAllocationDto
{
    public long AllocationId { get; init; }
    public long LotId { get; init; }
    public string LotNo { get; init; } = string.Empty;
    public long WarehouseId { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public long GodownId { get; init; }
    public string GodownName { get; init; } = string.Empty;
    public long StackId { get; init; }
    public string StackCode { get; init; } = string.Empty;
    public string StackName { get; init; } = string.Empty;
    public int AllocationSeq { get; init; }
    public long UnitId { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public int AllocatedBags { get; init; }
    public decimal AllocatedWeight { get; init; }
    public int ReleasedBags { get; init; }
    public decimal ReleasedWeight { get; init; }
    public int AvailableBags { get; init; }
    public decimal AvailableWeight { get; init; }
    public DateOnly AllocationDate { get; init; }
    public string AllocationStatus { get; init; } = "ACTIVE";
    public bool IsCancelled { get; init; }
    public string? CancellationReason { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
}

public sealed class LotDto
{
    public long LotId { get; init; }
    public long OrganizationId { get; init; }
    public string LotNo { get; init; } = string.Empty;
    public long InwardId { get; init; }
    public string InwardNo { get; init; } = string.Empty;
    public long WarehouseId { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public long TraderId { get; init; }
    public string TraderName { get; init; } = string.Empty;
    public long GrainId { get; init; }
    public string GrainName { get; init; } = string.Empty;
    public long UnitId { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public string? CropYear { get; init; }
    public string GradeCode { get; init; } = "FAQ";
    public string BagType { get; init; } = "JUTE_50KG";
    public decimal MoisturePct { get; init; }
    public int InitialBags { get; init; }
    public decimal InitialWeight { get; init; }
    public decimal NetDryWeight { get; init; }
    public int AllocatedBags { get; init; }
    public decimal AllocatedWeight { get; init; }
    public int UnallocatedBags { get; init; }
    public decimal UnallocatedWeight { get; init; }
    public int ReleasedBags { get; init; }
    public decimal ReleasedWeight { get; init; }
    public decimal ShrinkageWeight { get; init; }
    public int AvailableBags { get; init; }
    public decimal AvailableWeight { get; init; }
    public decimal MonthlyStorageRate { get; init; }
    public decimal DeclaredRatePerUnit { get; init; }
    public DateOnly DepositDate { get; init; }
    public DateOnly? ExpectedReleaseDate { get; init; }
    public string LotStatus { get; init; } = "OPEN";
    public string ApprovalStatus { get; init; } = "APPROVED";
    public bool IsCancelled { get; init; }
    public string? CancellationReason { get; init; }
    public int AllocationCount { get; init; }
    public string? StackSummary { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
    public DateTimeOffset? ModifiedOn { get; init; }
    public IReadOnlyList<LotAllocationDto> Allocations { get; init; } = [];
    public IReadOnlyList<QualityTestDto> QualityTests { get; init; } = [];
}

public sealed class CreateLotAllocationItemDto
{
    [Range(1, long.MaxValue)]
    public long GodownId { get; init; }

    [Range(1, long.MaxValue)]
    public long StackId { get; init; }

    [Range(0, 1000000)]
    public int AllocatedBags { get; init; }

    [Range(0.001, 1000000)]
    public decimal AllocatedWeight { get; init; }

    public DateOnly AllocationDate { get; init; } = DateOnly.FromDateTime(DateTime.UtcNow);
}

public sealed class CreateLotRequestDto
{
    [Range(1, long.MaxValue)]
    public long InwardId { get; init; }

    [MaxLength(50)]
    public string? CustomLotNo { get; init; }

    [MaxLength(15)]
    public string? CropYear { get; init; }

    [Required, RegularExpression("^(FAQ|GRADE_A|GRADE_B|GRADE_C|NON_FAQ|REJECTED)$")]
    public string GradeCode { get; init; } = "FAQ";

    [Required, RegularExpression("^(JUTE_50KG|JUTE_100KG|PP_50KG|PP_25KG|LOOSE_BULK|OTHER)$")]
    public string BagType { get; init; } = "JUTE_50KG";

    [Range(0, 100)]
    public decimal MoisturePct { get; init; }

    [Range(0, 1000000)]
    public int InitialBags { get; init; }

    [Range(0.001, 1000000)]
    public decimal InitialWeight { get; init; }

    [Range(0, 1000000)]
    public decimal MonthlyStorageRate { get; init; }

    [Range(0, 1000000)]
    public decimal DeclaredRatePerUnit { get; init; }

    public DateOnly DepositDate { get; init; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly? ExpectedReleaseDate { get; init; }

    /// <summary>
    /// Optional initial allocations to one or more godowns/stacks created atomically with the lot.
    /// </summary>
    public IReadOnlyList<CreateLotAllocationItemDto> Allocations { get; init; } = [];
}

public sealed class AllocateLotRequestDto
{
    [Required, MinLength(1)]
    public IReadOnlyList<CreateLotAllocationItemDto> Allocations { get; init; } = [];
}

public sealed class LotFilterDto
{
    public long? TraderId { get; init; }
    public long? GrainId { get; init; }
    public long? WarehouseId { get; init; }
    public long? GodownId { get; init; }
    public long? StackId { get; init; }
    public string? LotNo { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public string? Status { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}
