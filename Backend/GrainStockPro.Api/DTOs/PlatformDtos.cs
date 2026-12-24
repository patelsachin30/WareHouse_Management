using System.ComponentModel.DataAnnotations;

namespace GrainStockPro.Api.DTOs;

public sealed class PlatformSummaryDto
{
    public int TotalOrganizations { get; init; }
    public int ActiveOrganizations { get; init; }
    public int SuspendedOrganizations { get; init; }
    public int TotalWarehouses { get; init; }
    public int TotalUsers { get; init; }
}

public sealed class PlatformOrganizationDto
{
    public long OrganizationId { get; init; }
    public string OrganizationCode { get; init; } = string.Empty;
    public string OrganizationName { get; init; } = string.Empty;
    public string LegalName { get; init; } = string.Empty;
    public string? Gstin { get; init; }
    public string? Pan { get; init; }
    public string? WdraLicenseNo { get; init; }
    public string Email { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string AddressLine1 { get; init; } = string.Empty;
    public string? AddressLine2 { get; init; }
    public string City { get; init; } = string.Empty;
    public string State { get; init; } = string.Empty;
    public string Pincode { get; init; } = string.Empty;
    public string SubscriptionPlan { get; init; } = "STARTER";
    public string SubscriptionStatus { get; init; } = "ACTIVE";
    public int MaxWarehouses { get; init; }
    public bool IsActive { get; init; }
    public int WarehouseCount { get; init; }
    public int UserCount { get; init; }
    public string? PrimaryAdminEmail { get; init; }
    public string? PrimaryAdminUsername { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
    public DateTimeOffset? ModifiedOn { get; init; }
}

public sealed class OnboardOrganizationRequestDto
{
    [Required, MaxLength(30), RegularExpression("^[A-Za-z0-9-]+$", ErrorMessage = "Organization code can contain only letters, numbers, and hyphens.")]
    public string OrganizationCode { get; init; } = string.Empty;

    [Required, MaxLength(200)]
    public string OrganizationName { get; init; } = string.Empty;

    [Required, MaxLength(250)]
    public string LegalName { get; init; } = string.Empty;

    [MaxLength(15)]
    public string? Gstin { get; init; }

    [MaxLength(10)]
    public string? Pan { get; init; }

    [MaxLength(50)]
    public string? WdraLicenseNo { get; init; }

    [Required, EmailAddress, MaxLength(150)]
    public string Email { get; init; } = string.Empty;

    [Required, MaxLength(20)]
    public string Phone { get; init; } = string.Empty;

    [Required, MaxLength(250)]
    public string AddressLine1 { get; init; } = string.Empty;

    [MaxLength(250)]
    public string? AddressLine2 { get; init; }

    [Required, MaxLength(100)]
    public string City { get; init; } = string.Empty;

    [Required, MaxLength(100)]
    public string State { get; init; } = string.Empty;

    [Required, MaxLength(10)]
    public string Pincode { get; init; } = string.Empty;

    [Required, RegularExpression("^(TRIAL|STARTER|PROFESSIONAL|ENTERPRISE)$")]
    public string SubscriptionPlan { get; init; } = "STARTER";

    [Range(1, 500)]
    public int MaxWarehouses { get; init; } = 1;

    // Initial Organization SUPER_ADMIN Account
    [Required, MaxLength(150)]
    public string AdminFullName { get; init; } = string.Empty;

    [Required, MaxLength(60), RegularExpression("^[A-Za-z0-9._-]+$", ErrorMessage = "Username can contain only letters, numbers, dot, underscore, and hyphen.")]
    public string AdminUsername { get; init; } = string.Empty;

    [Required, EmailAddress, MaxLength(150)]
    public string AdminEmail { get; init; } = string.Empty;

    [Required, MaxLength(20)]
    public string AdminMobileNo { get; init; } = string.Empty;

    [Required, MinLength(8), MaxLength(100)]
    public string AdminPassword { get; init; } = string.Empty;
}

public sealed class UpdateOrganizationPlanRequestDto
{
    [Required, MaxLength(200)]
    public string OrganizationName { get; init; } = string.Empty;

    [Required, MaxLength(250)]
    public string LegalName { get; init; } = string.Empty;

    [Required, EmailAddress, MaxLength(150)]
    public string Email { get; init; } = string.Empty;

    [Required, MaxLength(20)]
    public string Phone { get; init; } = string.Empty;

    [Required, RegularExpression("^(TRIAL|STARTER|PROFESSIONAL|ENTERPRISE)$")]
    public string SubscriptionPlan { get; init; } = "STARTER";

    [Required, RegularExpression("^(ACTIVE|SUSPENDED|EXPIRED|CANCELLED)$")]
    public string SubscriptionStatus { get; init; } = "ACTIVE";

    [Range(1, 500)]
    public int MaxWarehouses { get; init; } = 1;

    public bool IsActive { get; init; } = true;
}

public sealed class ResetOrgAdminPasswordRequestDto
{
    [Required, MinLength(8), MaxLength(100)]
    public string NewPassword { get; init; } = string.Empty;
}
