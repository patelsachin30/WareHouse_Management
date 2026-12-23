using System.ComponentModel.DataAnnotations;

namespace GrainStockPro.Api.DTOs;

public sealed class LoginRequestDto
{
    [Required]
    [MaxLength(30)]
    public string OrganizationCode { get; init; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string EmailOrUsername { get; init; } = string.Empty;

    [Required]
    [MinLength(6)]
    public string Password { get; init; } = string.Empty;
}

public sealed class LoginResponseDto
{
    public string AccessToken { get; init; } = string.Empty;
    public string TokenType { get; init; } = "Bearer";
    public DateTimeOffset ExpiresAtUtc { get; init; }
    public AuthenticatedUserDto User { get; init; } = new();
}

public sealed class AuthenticatedUserDto
{
    public long UserId { get; init; }
    public long OrganizationId { get; init; }
    public string OrganizationCode { get; init; } = string.Empty;
    public string OrganizationName { get; init; } = string.Empty;
    public long RoleId { get; init; }
    public string RoleCode { get; init; } = string.Empty;
    public string RoleName { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string MobileNo { get; init; } = string.Empty;
    public DateTimeOffset? LastLoginOn { get; init; }
    public IReadOnlyList<PermissionSummaryDto> Permissions { get; init; } = [];
}

public sealed class PermissionSummaryDto
{
    public string ModuleCode { get; init; } = string.Empty;
    public string ModuleName { get; init; } = string.Empty;
    public bool CanView { get; init; }
    public bool CanCreate { get; init; }
    public bool CanEdit { get; init; }
    public bool CanDelete { get; init; }
    public bool CanApprove { get; init; }
    public bool CanCancel { get; init; }
    public bool CanExport { get; init; }
}

public sealed class ForgotPasswordRequestDto
{
    [Required]
    [MaxLength(30)]
    public string OrganizationCode { get; init; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(150)]
    public string Email { get; init; } = string.Empty;
}

public sealed class ForgotPasswordResponseDto
{
    public string Message { get; init; } =
        "If an account matches those details, password reset instructions have been queued.";
}

public sealed class ChangePasswordRequestDto
{
    [Required]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required]
    [MinLength(8)]
    [MaxLength(100)]
    public string NewPassword { get; init; } = string.Empty;
}
