using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class RolesController : ControllerBase
{
    private readonly IRoleManager _roleManager;

    public RolesController(IRoleManager roleManager)
    {
        _roleManager = roleManager;
    }

    /// <summary>
    /// Lists all roles and active user counts for the authenticated organization.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<RoleDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<RoleDto>>>> GetRoles(CancellationToken cancellationToken)
    {
        var roles = await _roleManager.GetRolesAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<RoleDto>>.Ok(roles));
    }

    /// <summary>
    /// Creates a new custom role within the authenticated organization.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<RoleDto>), StatusCodes.Status201Created)]
    public async Task<ActionResult<ApiResponse<RoleDto>>> CreateRole(
        [FromBody] CreateRoleRequestDto request,
        CancellationToken cancellationToken)
    {
        var role = await _roleManager.CreateRoleAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<RoleDto>.Ok(role, "Role created successfully."));
    }

    /// <summary>
    /// Updates role metadata within the authenticated organization.
    /// </summary>
    [HttpPut("{roleId:long}")]
    [ProducesResponseType(typeof(ApiResponse<RoleDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<RoleDto>>> UpdateRole(
        long roleId,
        [FromBody] UpdateRoleRequestDto request,
        CancellationToken cancellationToken)
    {
        var role = await _roleManager.UpdateRoleAsync(roleId, request, cancellationToken);
        return Ok(ApiResponse<RoleDto>.Ok(role, "Role updated successfully."));
    }

    /// <summary>
    /// Gets module permissions configured for a specific role.
    /// </summary>
    [HttpGet("{roleId:long}/permissions")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<RolePermissionDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<RolePermissionDto>>>> GetPermissions(
        long roleId,
        CancellationToken cancellationToken)
    {
        var permissions = await _roleManager.GetRolePermissionsAsync(roleId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<RolePermissionDto>>.Ok(permissions));
    }

    /// <summary>
    /// Saves module permissions for a role inside a PostgreSQL transaction.
    /// </summary>
    [HttpPut("{roleId:long}/permissions")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<RolePermissionDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<RolePermissionDto>>>> SavePermissions(
        long roleId,
        [FromBody] SaveRolePermissionsRequestDto request,
        CancellationToken cancellationToken)
    {
        var permissions = await _roleManager.SaveRolePermissionsAsync(roleId, request, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<RolePermissionDto>>.Ok(permissions, "Permissions saved successfully."));
    }
}
