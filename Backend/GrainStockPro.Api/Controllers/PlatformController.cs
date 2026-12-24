using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

/// <summary>
/// SaaS Platform Admin controller for onboarding and managing client warehouse organizations.
/// Strictly restricted to PLATFORM_ADMIN users in the GRAIN-PLATFORM system organization.
/// </summary>
[ApiController]
[Route("api/platform")]
[Authorize]
[RequirePlatformAdmin]
public sealed class PlatformController : ControllerBase
{
    private readonly IPlatformManager _manager;

    public PlatformController(IPlatformManager manager)
    {
        _manager = manager;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<PlatformSummaryDto>>> GetSummary(CancellationToken ct = default)
        => Ok(ApiResponse<PlatformSummaryDto>.Ok(await _manager.GetSummaryAsync(ct)));

    [HttpGet("organizations")]
    public async Task<ActionResult<ApiResponse<PagedResult<PlatformOrganizationDto>>>> GetOrganizations(
        [FromQuery] string? search,
        [FromQuery] string? subscriptionStatus,
        [FromQuery] string? subscriptionPlan,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<PlatformOrganizationDto>>.Ok(
            await _manager.GetOrganizationsAsync(search, subscriptionStatus, subscriptionPlan, page, pageSize, ct)));

    [HttpGet("organizations/next-code")]
    public async Task<ActionResult<ApiResponse<string>>> GetNextCode(CancellationToken ct = default)
        => Ok(ApiResponse<string>.Ok(await _manager.GetNextOrganizationCodeAsync(ct)));

    [HttpGet("organizations/{id:long}")]
    public async Task<ActionResult<ApiResponse<PlatformOrganizationDto>>> GetById(long id, CancellationToken ct = default)
        => Ok(ApiResponse<PlatformOrganizationDto>.Ok(await _manager.GetOrganizationByIdAsync(id, ct)));

    [HttpPost("organizations")]
    public async Task<ActionResult<ApiResponse<PlatformOrganizationDto>>> Onboard(
        [FromBody] OnboardOrganizationRequestDto request, CancellationToken ct = default)
    {
        var org = await _manager.OnboardOrganizationAsync(request, ct);
        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<PlatformOrganizationDto>.Ok(org, $"Organization '{org.OrganizationCode}' onboarded successfully with default roles, permissions, units, and admin account."));
    }

    [HttpPut("organizations/{id:long}")]
    public async Task<ActionResult<ApiResponse<PlatformOrganizationDto>>> Update(
        long id, [FromBody] UpdateOrganizationPlanRequestDto request, CancellationToken ct = default)
        => Ok(ApiResponse<PlatformOrganizationDto>.Ok(
            await _manager.UpdateOrganizationAsync(id, request, ct),
            "Organization details updated successfully."));

    [HttpPost("organizations/{id:long}/renew")]
    public async Task<ActionResult<ApiResponse<PlatformOrganizationDto>>> Renew(long id, CancellationToken ct = default)
    {
        var org = await _manager.RenewOrganizationAsync(id, ct);
        return Ok(ApiResponse<PlatformOrganizationDto>.Ok(
            org, $"Organization '{org.OrganizationCode}' renewed till {org.SubscriptionExpiresOn:dd MMM yyyy}."));
    }

    [HttpPost("organizations/{id:long}/reset-admin-password")]
    public async Task<ActionResult<ApiResponse<object>>> ResetAdminPassword(
        long id, [FromBody] ResetOrgAdminPasswordRequestDto request, CancellationToken ct = default)
    {
        await _manager.ResetPrimaryAdminPasswordAsync(id, request.NewPassword, ct);
        return Ok(ApiResponse<object>.Ok(new { }, "Primary admin password reset and account unlocked."));
    }

    [HttpGet("plans")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SubscriptionPlanDto>>>> GetPlans(CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<SubscriptionPlanDto>>.Ok(await _manager.GetPlansAsync(ct)));

    [HttpPost("plans")]
    public async Task<ActionResult<ApiResponse<SubscriptionPlanDto>>> CreatePlan(
        [FromBody] SaveSubscriptionPlanRequestDto request, CancellationToken ct = default)
    {
        var plan = await _manager.CreatePlanAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<SubscriptionPlanDto>.Ok(plan, $"Subscription plan '{plan.PlanCode}' created."));
    }

    [HttpPut("plans/{planId:long}")]
    public async Task<ActionResult<ApiResponse<SubscriptionPlanDto>>> UpdatePlan(
        long planId, [FromBody] SaveSubscriptionPlanRequestDto request, CancellationToken ct = default)
        => Ok(ApiResponse<SubscriptionPlanDto>.Ok(
            await _manager.UpdatePlanAsync(planId, request, ct),
            "Subscription plan updated successfully."));

    [HttpGet("audit-logs")]
    public async Task<ActionResult<ApiResponse<PagedResult<PlatformAuditLogDto>>>> GetAuditLogs(
        [FromQuery] string? actionType,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<PlatformAuditLogDto>>.Ok(
            await _manager.GetAuditLogsAsync(actionType, search, page, pageSize, ct)));

    [HttpGet("warehouse-stock")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PlatformWarehouseStockDto>>>> GetWarehouseStock(
        [FromQuery] long? organizationId,
        [FromQuery] string? search,
        CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<PlatformWarehouseStockDto>>.Ok(
            await _manager.GetWarehouseStockAsync(organizationId, search, ct)));
}
