using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class UsersController : ControllerBase
{
    private readonly IUserManager _userManager;

    public UsersController(IUserManager userManager)
    {
        _userManager = userManager;
    }

    /// <summary>
    /// Lists users belonging to the authenticated user's organization.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<UserListItemDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<UserListItemDto>>>> GetUsers(
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var users = await _userManager.GetUsersAsync(search, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<UserListItemDto>>.Ok(users));
    }

    [HttpGet("paged")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<UserListItemDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<UserListItemDto>>>> GetPagedUsers(
        [FromQuery] string? search,
        [FromQuery] bool? isActive,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await _userManager.GetPagedUsersAsync(search, isActive, page, pageSize, cancellationToken);
        return Ok(ApiResponse<PagedResult<UserListItemDto>>.Ok(result));
    }

    [HttpGet("lookup")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<LookupItemDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LookupItemDto>>>> GetLookup(
        CancellationToken cancellationToken = default)
    {
        var items = await _userManager.GetLookupAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<LookupItemDto>>.Ok(items));
    }

    /// <summary>
    /// Gets a single user within the authenticated user's organization.
    /// </summary>
    [HttpGet("{userId:long}")]
    [ProducesResponseType(typeof(ApiResponse<UserListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<UserListItemDto>>> GetUserById(
        long userId,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserByIdAsync(userId, cancellationToken);
        return Ok(ApiResponse<UserListItemDto>.Ok(user));
    }

    /// <summary>
    /// Creates a new user with a BCrypt-hashed password inside the authenticated organization.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<UserListItemDto>), StatusCodes.Status201Created)]
    public async Task<ActionResult<ApiResponse<UserListItemDto>>> CreateUser(
        [FromBody] CreateUserRequestDto request,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.CreateUserAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<UserListItemDto>.Ok(user, "User created successfully."));
    }

    /// <summary>
    /// Updates user profile and role assignment within the authenticated organization.
    /// </summary>
    [HttpPut("{userId:long}")]
    [ProducesResponseType(typeof(ApiResponse<UserListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<UserListItemDto>>> UpdateUser(
        long userId,
        [FromBody] UpdateUserRequestDto request,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.UpdateUserAsync(userId, request, cancellationToken);
        return Ok(ApiResponse<UserListItemDto>.Ok(user, "User updated successfully."));
    }

    /// <summary>
    /// Activates, deactivates, or unlocks a user account.
    /// </summary>
    [HttpPatch("{userId:long}/status")]
    [ProducesResponseType(typeof(ApiResponse<UserListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<UserListItemDto>>> UpdateUserStatus(
        long userId,
        [FromBody] UpdateUserStatusRequestDto request,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.UpdateUserStatusAsync(userId, request, cancellationToken);
        return Ok(ApiResponse<UserListItemDto>.Ok(user, "User status updated."));
    }

    /// <summary>
    /// Resets a user's password (admin only) and clears any active lockout.
    /// </summary>
    [HttpPost("{userId:long}/reset-password")]
    [ProducesResponseType(typeof(ApiResponse<object?>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<object?>>> ResetPassword(
        long userId,
        [FromBody] ResetUserPasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        await _userManager.ResetPasswordAsync(userId, request, cancellationToken);
        return Ok(ApiResponse<object?>.Ok(null, "User password reset successfully."));
    }
}
