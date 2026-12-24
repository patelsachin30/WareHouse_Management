using System.ComponentModel.DataAnnotations;

namespace GrainStockPro.Api.DTOs;

public sealed class OrganizationBrandingDto
{
    public long OrganizationId { get; init; }
    public string OrganizationCode { get; init; } = string.Empty;
    public string OrganizationName { get; init; } = string.Empty;
    public string? LogoDataUrl { get; init; }
    public string? SignatureDataUrl { get; init; }
    public string? ReceiptFooterNote { get; init; }
}

public sealed class UpdateOrganizationBrandingRequestDto
{
    public string? LogoDataUrl { get; init; }
    public string? SignatureDataUrl { get; init; }

    [MaxLength(300)]
    public string? ReceiptFooterNote { get; init; }
}

public sealed class OrganizationBrandingAssets
{
    public byte[]? LogoBytes { get; init; }
    public byte[]? SignatureBytes { get; init; }
    public string? FooterNote { get; init; }
    public byte[]? QrCodeBytes { get; init; }
    public string? VerificationUrl { get; init; }
}

public sealed class PublicReceiptVerifyDto
{
    public bool Found { get; init; }
    public string ReceiptNo { get; init; } = string.Empty;
    public DateOnly ReceiptDate { get; init; }
    public string ReceiptType { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string OrganizationName { get; init; } = string.Empty;
    public string WarehouseName { get; init; } = string.Empty;
    public string TraderName { get; init; } = string.Empty;
    public string? GrainSummary { get; init; }
    public int TotalBags { get; init; }
    public decimal TotalQuantity { get; init; }
    public string UnitCode { get; init; } = "QTL";
    public bool IsCancelled { get; init; }
    public string? CancellationReason { get; init; }
    public DateTimeOffset VerifiedAtUtc { get; init; }
}

public sealed class PublicGatePassVerifyDto
{
    public bool Found { get; init; }
    public string GatePassNo { get; init; } = string.Empty;
    public string OutwardNo { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string OrganizationName { get; init; } = string.Empty;
    public string WarehouseName { get; init; } = string.Empty;
    public string VehicleNo { get; init; } = string.Empty;
    public int TotalBags { get; init; }
    public decimal TotalWeight { get; init; }
    public string UnitCode { get; init; } = "QTL";
    public DateTimeOffset IssuedOn { get; init; }
    public bool IsCancelled { get; init; }
    public DateTimeOffset VerifiedAtUtc { get; init; }
}

public sealed class PlatformAuditLogDto
{
    public long AuditId { get; init; }
    public string ActionType { get; init; } = string.Empty;
    public string TargetType { get; init; } = string.Empty;
    public long? TargetId { get; init; }
    public string? TargetCode { get; init; }
    public string Details { get; init; } = string.Empty;
    public long? PerformedByUserId { get; init; }
    public string? PerformedByEmail { get; init; }
    public DateTimeOffset PerformedOn { get; init; }
}
