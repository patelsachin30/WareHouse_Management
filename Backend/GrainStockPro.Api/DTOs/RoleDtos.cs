using System.ComponentModel.DataAnnotations;

namespace GrainStockPro.Api.DTOs;

public sealed class RoleDto
{
    public long RoleId { get; init; }
    public long OrganizationId { get; init; }
    public string RoleCode { get; init; } = string.Empty;
    public string RoleName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public bool IsSystemRole { get; init; }
    public bool IsActive { get; init; }
    public int UserCount { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
}

public sealed class CreateRoleRequestDto
{
    [Required]
    [MaxLength(40)]
    public string RoleCode { get; init; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string RoleName { get; init; } = string.Empty;

    [MaxLength(300)]
    public string? Description { get; init; }
}

public sealed class UpdateRoleRequestDto
{
    [Required]
    [MaxLength(100)]
    public string RoleName { get; init; } = string.Empty;

    [MaxLength(300)]
    public string? Description { get; init; }

    public bool IsActive { get; init; } = true;
}

public sealed class RolePermissionDto
{
    public long RolePermissionId { get; init; }
    public long RoleId { get; init; }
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

public sealed class SaveRolePermissionItemDto
{
    [Required]
    [MaxLength(50)]
    public string ModuleCode { get; init; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string ModuleName { get; init; } = string.Empty;

    public bool CanView { get; init; }
    public bool CanCreate { get; init; }
    public bool CanEdit { get; init; }
    public bool CanDelete { get; init; }
    public bool CanApprove { get; init; }
    public bool CanCancel { get; init; }
    public bool CanExport { get; init; }
}

public sealed class SaveRolePermissionsRequestDto
{
    [Required]
    public IReadOnlyList<SaveRolePermissionItemDto> Permissions { get; init; } = [];
}
