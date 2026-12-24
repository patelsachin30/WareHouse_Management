using System.ComponentModel.DataAnnotations;

namespace GrainStockPro.Api.DTOs;

// =============================================================================
// CONFIGURABLE BILLING RATE CONFIG
// =============================================================================
public sealed class BillingRateConfigDto
{
    public long RateConfigId { get; init; }
    public long OrganizationId { get; init; }
    public long? WarehouseId { get; init; }
    public string? WarehouseName { get; init; }
    public long? GrainId { get; init; }
    public string? GrainName { get; init; }
    public string ConfigCode { get; init; } = string.Empty;
    public string ConfigName { get; init; } = string.Empty;
    public string ChargeType { get; init; } = "STORAGE";
    public string RateMethod { get; init; } = "MONTHLY_PER_QUINTAL";
    public decimal RateAmount { get; init; }
    public int MinBillDays { get; init; }
    public bool ProrateDaily { get; init; }
    public int DaysInMonthBasis { get; init; } = 30;
    public decimal DefaultCgstPct { get; init; }
    public decimal DefaultSgstPct { get; init; }
    public decimal DefaultIgstPct { get; init; }
    public bool IsActive { get; init; }
}

public sealed class SaveBillingRateConfigRequestDto
{
    public long? WarehouseId { get; init; }
    public long? GrainId { get; init; }

    [Required, MaxLength(40)]
    public string ConfigCode { get; init; } = string.Empty;

    [Required, MaxLength(150)]
    public string ConfigName { get; init; } = string.Empty;

    [Required, RegularExpression("^(STORAGE|HANDLING|WEIGHMENT|FUMIGATION|QUALITY_TEST|INSURANCE|LATE_FEE|OTHER)$")]
    public string ChargeType { get; init; } = "STORAGE";

    [Required, RegularExpression("^(DAILY_PER_QUINTAL|DAILY_PER_BAG|MONTHLY_PER_QUINTAL|MONTHLY_PER_BAG|FIXED_PER_QUINTAL|FIXED_PER_BAG|FLAT_AMOUNT)$")]
    public string RateMethod { get; init; } = "MONTHLY_PER_QUINTAL";

    [Range(0, 10000000)]
    public decimal RateAmount { get; init; }

    [Range(0, 365)]
    public int MinBillDays { get; init; } = 1;

    public bool ProrateDaily { get; init; } = true;

    [Range(28, 31)]
    public int DaysInMonthBasis { get; init; } = 30;

    [Range(0, 100)]
    public decimal DefaultCgstPct { get; init; }

    [Range(0, 100)]
    public decimal DefaultSgstPct { get; init; }

    [Range(0, 100)]
    public decimal DefaultIgstPct { get; init; }

    public bool IsActive { get; init; } = true;
}

// =============================================================================
// CHARGE CALCULATION & STORAGE CHARGES
// =============================================================================
public sealed class ChargeCalculationPreviewDto
{
    public string RateMethod { get; init; } = string.Empty;
    public int ActualDays { get; init; }
    public int EffectiveDays { get; init; }
    public decimal BillableUnits { get; init; }
    public decimal RatePerUnit { get; init; }
    public decimal BaseAmount { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal TaxableAmount { get; init; }
    public decimal TaxAmount { get; init; }
    public decimal TotalAmount { get; init; }
    public string CalculationFormula { get; init; } = string.Empty;
}

public sealed class CalculateChargeRequestDto
{
    [Range(1, long.MaxValue)]
    public long LotId { get; init; }

    [Range(1, long.MaxValue)]
    public long RateConfigId { get; init; }

    public DateOnly BillingFrom { get; init; }
    public DateOnly BillingTo { get; init; }

    [Range(0, 1000000)]
    public decimal? OverrideRateAmount { get; init; }

    [Range(0, 10000000)]
    public decimal DiscountAmount { get; init; }

    [Range(0, 100)]
    public decimal? CgstPct { get; init; }
    [Range(0, 100)]
    public decimal? SgstPct { get; init; }
    [Range(0, 100)]
    public decimal? IgstPct { get; init; }
    public DateOnly? DueDate { get; init; }

    [MaxLength(500)]
    public string? Remarks { get; init; }
}

public sealed class StorageChargeDto
{
    public long ChargeId { get; init; }
    public string ChargeNo { get; init; } = string.Empty;
    public long WarehouseId { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public long TraderId { get; init; }
    public string TraderName { get; init; } = string.Empty;
    public long LotId { get; init; }
    public string LotNo { get; init; } = string.Empty;
    public string GrainName { get; init; } = string.Empty;
    public string ChargeType { get; init; } = "STORAGE";
    public DateOnly BillingFrom { get; init; }
    public DateOnly BillingTo { get; init; }
    public int BillingDays { get; init; }
    public decimal BillableWeight { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public decimal RatePerUnit { get; init; }
    public decimal BaseAmount { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal TaxableAmount { get; init; }
    public decimal CgstPct { get; init; }
    public decimal SgstPct { get; init; }
    public decimal IgstPct { get; init; }
    public decimal TaxAmount { get; init; }
    public decimal TotalAmount { get; init; }
    public decimal PaidAmount { get; init; }
    public decimal BalanceAmount { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? Remarks { get; init; }
    public string ChargeStatus { get; init; } = "BILLED";
    public bool IsCancelled { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
}

public sealed class ChargeFilterDto
{
    public long? TraderId { get; init; }
    public long? LotId { get; init; }
    public string? ChargeType { get; init; }
    public string? Status { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}

// =============================================================================
// PAYMENTS & TRADER LEDGER
// =============================================================================
public sealed class RecordPaymentRequestDto
{
    public DateOnly PaymentDate { get; init; } = DateOnly.FromDateTime(DateTime.UtcNow);

    [Range(1, long.MaxValue)]
    public long TraderId { get; init; }

    [Range(1, long.MaxValue)]
    public long WarehouseId { get; init; }

    public long? ChargeId { get; init; }

    [Required, RegularExpression("^(RECEIPT|ADVANCE|REFUND|ADJUSTMENT)$")]
    public string PaymentType { get; init; } = "RECEIPT";

    [Required, RegularExpression("^(CASH|NEFT|RTGS|IMPS|UPI|CHEQUE|DD|ADJUSTMENT)$")]
    public string PaymentMode { get; init; } = "NEFT";

    [MaxLength(80)]
    public string? ReferenceNo { get; init; }

    [MaxLength(150)]
    public string? BankName { get; init; }

    [Range(0.01, 1000000000)]
    public decimal PaymentAmount { get; init; }

    [MaxLength(500)]
    public string? Remarks { get; init; }
}

public sealed class PaymentDto
{
    public long PaymentId { get; init; }
    public string OrganizationName { get; init; } = string.Empty;
    public string PaymentNo { get; init; } = string.Empty;
    public DateOnly PaymentDate { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public string? WarehouseAddress { get; init; }
    public long TraderId { get; init; }
    public string TraderName { get; init; } = string.Empty;
    public string? TraderMobile { get; init; }
    public long? ChargeId { get; init; }
    public string? ChargeNo { get; init; }
    public string PaymentType { get; init; } = "RECEIPT";
    public string PaymentMode { get; init; } = "NEFT";
    public string? ReferenceNo { get; init; }
    public string? BankName { get; init; }
    public decimal PaymentAmount { get; init; }
    public decimal AllocatedAmount { get; init; }
    public decimal UnallocatedAmount { get; init; }
    public string PaymentStatus { get; init; } = "CLEARED";
    public string? Remarks { get; init; }
    public bool IsCancelled { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
}

public sealed class TraderLedgerEntryDto
{
    public long TraderLedgerId { get; init; }
    public string EntryNo { get; init; } = string.Empty;
    public DateTimeOffset EntryDate { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public string TraderName { get; init; } = string.Empty;
    public string SourceType { get; init; } = string.Empty;
    public string EntryType { get; init; } = string.Empty;
    public decimal DebitAmount { get; init; }
    public decimal CreditAmount { get; init; }
    public decimal RunningBalance { get; init; }
    public string Narration { get; init; } = string.Empty;
    public string? CreatedByName { get; init; }
}

public sealed class TraderOutstandingSummaryDto
{
    public long TraderId { get; init; }
    public string TraderCode { get; init; } = string.Empty;
    public string TraderName { get; init; } = string.Empty;
    public decimal TotalBilled { get; init; }
    public decimal TotalPaid { get; init; }
    public decimal OutstandingBalance { get; init; }
    public int OpenInvoices { get; init; }
}

public sealed class CancelBillingItemRequestDto
{
    [Required, MinLength(5), MaxLength(500)]
    public string Reason { get; init; } = string.Empty;
}

public sealed class AllocatePaymentRequestDto
{
    [Range(1, long.MaxValue)]
    public long ChargeId { get; init; }

    [Range(0.01, 100000000)]
    public decimal Amount { get; init; }
}
