using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Managers.Interfaces;

public interface IRoleManager
{
    Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken cancellationToken = default);
    Task<RoleDto> CreateRoleAsync(CreateRoleRequestDto request, CancellationToken cancellationToken = default);
    Task<RoleDto> UpdateRoleAsync(long roleId, UpdateRoleRequestDto request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RolePermissionDto>> GetRolePermissionsAsync(long roleId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RolePermissionDto>> SaveRolePermissionsAsync(long roleId, SaveRolePermissionsRequestDto request, CancellationToken cancellationToken = default);
}
