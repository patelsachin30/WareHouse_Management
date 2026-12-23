using System.ComponentModel.DataAnnotations;

namespace GrainStockPro.Api.DTOs;

public sealed class MasterStatusRequestDto
{
    public bool IsActive { get; init; }
}

// =============================================================================
// UNIT MASTER
// =============================================================================
public sealed class UnitDto
{
    public long UnitId { get; init; }
    public long OrganizationId { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public string UnitName { get; init; } = string.Empty;
    public string UnitCategory { get; init; } = "WEIGHT";
    public decimal BaseFactorKg { get; init; }
    public short DecimalPlaces { get; init; }
    public bool IsBaseUnit { get; init; }
    public bool IsActive { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
    public DateTimeOffset? ModifiedOn { get; init; }
}

public sealed class SaveUnitRequestDto
{
    [Required, MaxLength(20)]
    public string UnitCode { get; init; } = string.Empty;

    [Required, MaxLength(80)]
    public string UnitName { get; init; } = string.Empty;

    [Required, RegularExpression("^(WEIGHT|COUNT|VOLUME)$")]
    public string UnitCategory { get; init; } = "WEIGHT";

    [Range(0.001, 1000000)]
    public decimal BaseFactorKg { get; init; }

    [Range(0, 3)]
    public short DecimalPlaces { get; init; } = 3;

    public bool IsBaseUnit { get; init; }
}

// =============================================================================
// GRAIN MASTER
// =============================================================================
public sealed class GrainDto
{
    public long GrainId { get; init; }
    public long OrganizationId { get; init; }
    public string GrainCode { get; init; } = string.Empty;
    public string GrainName { get; init; } = string.Empty;
    public string? VarietyName { get; init; }
    public string? HsnCode { get; init; }
    public long DefaultUnitId { get; init; }
    public string DefaultUnitCode { get; init; } = string.Empty;
    public string DefaultUnitName { get; init; } = string.Empty;
    public decimal StandardBagWeight { get; init; }
    public decimal MaxAllowedMoisturePct { get; init; }
    public decimal MaxForeignMatterPct { get; init; }
    public decimal MaxDamagedGrainPct { get; init; }
    public decimal DefaultMonthlyRate { get; init; }
    public decimal GstPct { get; init; }
    public int ShelfLifeDays { get; init; }
    public bool IsActive { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
    public DateTimeOffset? ModifiedOn { get; init; }
}

public sealed class SaveGrainRequestDto
{
    [Required, MaxLength(30)]
    public string GrainCode { get; init; } = string.Empty;

    [Required, MaxLength(100)]
    public string GrainName { get; init; } = string.Empty;

    [MaxLength(100)]
    public string? VarietyName { get; init; }

    [MaxLength(15)]
    public string? HsnCode { get; init; }

    [Range(1, long.MaxValue)]
    public long DefaultUnitId { get; init; }

    [Range(0.001, 10000)]
    public decimal StandardBagWeight { get; init; }

    [Range(0, 100)]
    public decimal MaxAllowedMoisturePct { get; init; } = 12.00m;

    [Range(0, 100)]
    public decimal MaxForeignMatterPct { get; init; } = 2.00m;

    [Range(0, 100)]
    public decimal MaxDamagedGrainPct { get; init; } = 3.00m;

    [Range(0, 1000000)]
    public decimal DefaultMonthlyRate { get; init; }

    [Range(0, 100)]
    public decimal GstPct { get; init; }

    [Range(1, 3650)]
    public int ShelfLifeDays { get; init; } = 365;
}

// =============================================================================
// WAREHOUSE MASTER
// =============================================================================
public sealed class WarehouseDto
{
    public long WarehouseId { get; init; }
    public long OrganizationId { get; init; }
    public string WarehouseCode { get; init; } = string.Empty;
    public string WarehouseName { get; init; } = string.Empty;
    public string? WdraRegNo { get; init; }
    public DateOnly? LicenseValidTill { get; init; }
    public long? ManagerUserId { get; init; }
    public string? ManagerName { get; init; }
    public string? ContactPhone { get; init; }
    public string AddressLine1 { get; init; } = string.Empty;
    public string? AddressLine2 { get; init; }
    public string City { get; init; } = string.Empty;
    public string? District { get; init; }
    public string State { get; init; } = string.Empty;
    public string Pincode { get; init; } = string.Empty;
    public decimal TotalCapacity { get; init; }
    public long CapacityUnitId { get; init; }
    public string CapacityUnitCode { get; init; } = string.Empty;
    public int GodownCount { get; init; }
    public bool IsActive { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
    public DateTimeOffset? ModifiedOn { get; init; }
}

public sealed class SaveWarehouseRequestDto
{
    [Required, MaxLength(30)]
    public string WarehouseCode { get; init; } = string.Empty;

    [Required, MaxLength(150)]
    public string WarehouseName { get; init; } = string.Empty;

    [MaxLength(50)]
    public string? WdraRegNo { get; init; }

    public DateOnly? LicenseValidTill { get; init; }

    public long? ManagerUserId { get; init; }

    [MaxLength(20)]
    public string? ContactPhone { get; init; }

    [Required, MaxLength(250)]
    public string AddressLine1 { get; init; } = string.Empty;

    [MaxLength(250)]
    public string? AddressLine2 { get; init; }

    [Required, MaxLength(100)]
    public string City { get; init; } = string.Empty;

    [MaxLength(100)]
    public string? District { get; init; }

    [Required, MaxLength(100)]
    public string State { get; init; } = string.Empty;

    [Required, MaxLength(10)]
    public string Pincode { get; init; } = string.Empty;

    [Range(0, 100000000)]
    public decimal TotalCapacity { get; init; }

    [Range(1, long.MaxValue)]
    public long CapacityUnitId { get; init; }
}

// =============================================================================
// GODOWN MASTER
// =============================================================================
public sealed class GodownDto
{
    public long GodownId { get; init; }
    public long OrganizationId { get; init; }
    public long WarehouseId { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public string GodownCode { get; init; } = string.Empty;
    public string GodownName { get; init; } = string.Empty;
    public string GodownType { get; init; } = "COVERED";
    public decimal? LengthFt { get; init; }
    public decimal? WidthFt { get; init; }
    public decimal? HeightFt { get; init; }
    public decimal TotalCapacity { get; init; }
    public decimal OccupiedCapacity { get; init; }
    public long CapacityUnitId { get; init; }
    public string CapacityUnitCode { get; init; } = string.Empty;
    public bool IsFumigated { get; init; }
    public DateOnly? LastFumigationDate { get; init; }
    public int StackCount { get; init; }
    public bool IsActive { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
    public DateTimeOffset? ModifiedOn { get; init; }
}

public sealed class SaveGodownRequestDto
{
    [Range(1, long.MaxValue)]
    public long WarehouseId { get; init; }

    [Required, MaxLength(30)]
    public string GodownCode { get; init; } = string.Empty;

    [Required, MaxLength(150)]
    public string GodownName { get; init; } = string.Empty;

    [Required, RegularExpression("^(COVERED|OPEN_PLINTH|SILO|COLD_STORAGE)$")]
    public string GodownType { get; init; } = "COVERED";

    [Range(0.001, 10000)]
    public decimal? LengthFt { get; init; }

    [Range(0.001, 10000)]
    public decimal? WidthFt { get; init; }

    [Range(0.001, 1000)]
    public decimal? HeightFt { get; init; }

    [Range(0.001, 100000000)]
    public decimal TotalCapacity { get; init; }

    [Range(1, long.MaxValue)]
    public long CapacityUnitId { get; init; }

    public bool IsFumigated { get; init; }

    public DateOnly? LastFumigationDate { get; init; }
}

// =============================================================================
// STACK MASTER
// =============================================================================
public sealed class StackDto
{
    public long StackId { get; init; }
    public long OrganizationId { get; init; }
    public long WarehouseId { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public long GodownId { get; init; }
    public string GodownName { get; init; } = string.Empty;
    public string StackCode { get; init; } = string.Empty;
    public string StackName { get; init; } = string.Empty;
    public string? RowNo { get; init; }
    public string? ColumnNo { get; init; }
    public int MaxBags { get; init; }
    public decimal MaxWeight { get; init; }
    public int CurrentBags { get; init; }
    public decimal CurrentWeight { get; init; }
    public long CapacityUnitId { get; init; }
    public string CapacityUnitCode { get; init; } = string.Empty;
    public string StackStatus { get; init; } = "EMPTY";
    public bool IsActive { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
    public DateTimeOffset? ModifiedOn { get; init; }
}

public sealed class SaveStackRequestDto
{
    [Range(1, long.MaxValue)]
    public long WarehouseId { get; init; }

    [Range(1, long.MaxValue)]
    public long GodownId { get; init; }

    [Required, MaxLength(30)]
    public string StackCode { get; init; } = string.Empty;

    [Required, MaxLength(100)]
    public string StackName { get; init; } = string.Empty;

    [MaxLength(20)]
    public string? RowNo { get; init; }

    [MaxLength(20)]
    public string? ColumnNo { get; init; }

    [Range(1, 1000000)]
    public int MaxBags { get; init; }

    [Range(0.001, 10000000)]
    public decimal MaxWeight { get; init; }

    [Range(1, long.MaxValue)]
    public long CapacityUnitId { get; init; }

    [Required, RegularExpression("^(EMPTY|PARTIAL|FULL|BLOCKED|FUMIGATION)$")]
    public string StackStatus { get; init; } = "EMPTY";
}

// =============================================================================
// TRADER MASTER
// =============================================================================
public sealed class TraderDto
{
    public long TraderId { get; init; }
    public long OrganizationId { get; init; }
    public string TraderCode { get; init; } = string.Empty;
    public string TraderType { get; init; } = "TRADER";
    public string BusinessName { get; init; } = string.Empty;
    public string ContactPerson { get; init; } = string.Empty;
    public string MobileNo { get; init; } = string.Empty;
    public string? AlternateMobile { get; init; }
    public string? Email { get; init; }
    public string? Gstin { get; init; }
    public string? Pan { get; init; }
    public string? MandiLicenseNo { get; init; }
    public string? AadhaarLast4 { get; init; }
    public string AddressLine1 { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public string? District { get; init; }
    public string State { get; init; } = string.Empty;
    public string Pincode { get; init; } = string.Empty;
    public string? BankName { get; init; }
    public string? BankAccountNo { get; init; }
    public string? BankIfsc { get; init; }
    public decimal CreditLimit { get; init; }
    public decimal OpeningBalance { get; init; }
    public decimal CurrentBalance { get; init; }
    public string KycStatus { get; init; } = "PENDING";
    public string ApprovalStatus { get; init; } = "APPROVED";
    public bool IsActive { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
    public DateTimeOffset? ModifiedOn { get; init; }
}

public sealed class SaveTraderRequestDto
{
    [Required, MaxLength(30)]
    public string TraderCode { get; init; } = string.Empty;

    [Required, RegularExpression("^(TRADER|FARMER|FPO|MILLER|CORPORATE)$")]
    public string TraderType { get; init; } = "TRADER";

    [Required, MaxLength(200)]
    public string BusinessName { get; init; } = string.Empty;

    [Required, MaxLength(150)]
    public string ContactPerson { get; init; } = string.Empty;

    [Required, MaxLength(20)]
    public string MobileNo { get; init; } = string.Empty;

    [MaxLength(20)]
    public string? AlternateMobile { get; init; }

    [EmailAddress, MaxLength(150)]
    public string? Email { get; init; }

    [MaxLength(15)]
    public string? Gstin { get; init; }

    [MaxLength(10)]
    public string? Pan { get; init; }

    [MaxLength(50)]
    public string? MandiLicenseNo { get; init; }

    [RegularExpression("^\\d{4}$")]
    public string? AadhaarLast4 { get; init; }

    [Required, MaxLength(250)]
    public string AddressLine1 { get; init; } = string.Empty;

    [Required, MaxLength(100)]
    public string City { get; init; } = string.Empty;

    [MaxLength(100)]
    public string? District { get; init; }

    [Required, MaxLength(100)]
    public string State { get; init; } = string.Empty;

    [Required, MaxLength(10)]
    public string Pincode { get; init; } = string.Empty;

    [MaxLength(150)]
    public string? BankName { get; init; }

    [MaxLength(40)]
    public string? BankAccountNo { get; init; }

    [MaxLength(15)]
    public string? BankIfsc { get; init; }

    [Range(0, 1000000000)]
    public decimal CreditLimit { get; init; }

    public decimal OpeningBalance { get; init; }

    [Required, RegularExpression("^(PENDING|VERIFIED|REJECTED)$")]
    public string KycStatus { get; init; } = "PENDING";
}
