using System.ComponentModel.DataAnnotations;

namespace GrainStockPro.Api.DTOs;

public sealed class UserListItemDto
{
    public long UserId { get; init; }
    public long OrganizationId { get; init; }
    public long RoleId { get; init; }
    public string RoleCode { get; init; } = string.Empty;
    public string RoleName { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string MobileNo { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public bool IsLocked { get; init; }
    public bool IsActive { get; init; }
    public DateTimeOffset? LastLoginOn { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
}

public sealed class CreateUserRequestDto
{
    [Required]
    public long RoleId { get; init; }

    [Required]
    [MaxLength(80)]
    public string Username { get; init; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(150)]
    public string Email { get; init; } = string.Empty;

    [Required]
    [MaxLength(20)]
    public string MobileNo { get; init; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string FullName { get; init; } = string.Empty;

    [Required]
    [MinLength(8)]
    [MaxLength(100)]
    public string Password { get; init; } = string.Empty;
}

public sealed class UpdateUserRequestDto
{
    [Required]
    public long RoleId { get; init; }

    [Required]
    [EmailAddress]
    [MaxLength(150)]
    public string Email { get; init; } = string.Empty;

    [Required]
    [MaxLength(20)]
    public string MobileNo { get; init; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string FullName { get; init; } = string.Empty;
}

public sealed class UpdateUserStatusRequestDto
{
    public bool IsActive { get; init; }
    public bool UnlockAccount { get; init; }
}

public sealed class ResetUserPasswordRequestDto
{
    [Required]
    [MinLength(8)]
    [MaxLength(100)]
    public string NewPassword { get; init; } = string.Empty;
}
