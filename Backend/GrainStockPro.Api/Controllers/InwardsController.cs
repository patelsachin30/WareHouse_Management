using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class InwardsController : ControllerBase
{
    private readonly IInwardManager _inwardManager;

    public InwardsController(IInwardManager inwardManager)
    {
        _inwardManager = inwardManager;
    }

    /// <summary>
    /// Searches the Grain Inward register with pagination and filters (Trader, Date Range, Vehicle No, Status).
    /// </summary>
    [HttpGet]
    [RequirePermission("INWARD", PermissionAction.View)]
    public async Task<ActionResult<ApiResponse<PagedResult<InwardDto>>>> GetPaged(
        [FromQuery] InwardFilterDto filter,
        CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<InwardDto>>.Ok(await _inwardManager.GetPagedAsync(filter, ct)));

    /// <summary>
    /// Returns submitted inward entries with remaining un-lotted weight ready for Lot Creation.
    /// </summary>
    [HttpGet("ready-for-lots")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<InwardDto>>>> GetReadyForLots(CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<InwardDto>>.Ok(await _inwardManager.GetReadyForLotsAsync(ct)));

    /// <summary>
    /// Gets full inward entry details including all associated weighment slips.
    /// </summary>
    [HttpGet("{inwardId:long}")]
    public async Task<ActionResult<ApiResponse<InwardDto>>> GetById(long inwardId, CancellationToken ct = default)
        => Ok(ApiResponse<InwardDto>.Ok(await _inwardManager.GetByIdAsync(inwardId, ct)));

    /// <summary>
    /// Creates a new Grain Inward entry (Draft or Submit) with auto-generated Inward No and weighment slip(s).
    /// </summary>
    [HttpPost]
    [RequirePermission("INWARD", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<InwardDto>>> Create(
        [FromBody] SaveInwardRequestDto request,
        CancellationToken ct = default)
    {
        var result = await _inwardManager.CreateAsync(request, ct);
        var message = request.Submit
            ? $"Inward {result.InwardNo} submitted and is now ready for Lot Creation."
            : $"Inward {result.InwardNo} saved as Draft.";
        return StatusCode(StatusCodes.Status201Created, ApiResponse<InwardDto>.Ok(result, message));
    }

    /// <summary>
    /// Updates a DRAFT inward entry and optionally submits it for Lot Creation.
    /// </summary>
    [HttpPut("{inwardId:long}")]
    [RequirePermission("INWARD", PermissionAction.Edit)]
    public async Task<ActionResult<ApiResponse<InwardDto>>> Update(
        long inwardId,
        [FromBody] SaveInwardRequestDto request,
        CancellationToken ct = default)
    {
        var result = await _inwardManager.UpdateAsync(inwardId, request, ct);
        var message = request.Submit
            ? $"Inward {result.InwardNo} submitted and is now ready for Lot Creation."
            : $"Inward {result.InwardNo} draft updated.";
        return Ok(ApiResponse<InwardDto>.Ok(result, message));
    }

    /// <summary>
    /// Submits an existing DRAFT inward entry so it becomes available for Lot Creation.
    /// </summary>
    [HttpPost("{inwardId:long}/submit")]
    [RequirePermission("INWARD", PermissionAction.Edit)]
    public async Task<ActionResult<ApiResponse<InwardDto>>> Submit(long inwardId, CancellationToken ct = default)
    {
        var result = await _inwardManager.SubmitAsync(inwardId, ct);
        return Ok(ApiResponse<InwardDto>.Ok(result, $"Inward {result.InwardNo} submitted for Lot Creation."));
    }

    /// <summary>
    /// Appends an additional weighment slip (e.g., TARE, REWEIGH) to an existing inward entry.
    /// </summary>
    [HttpPost("{inwardId:long}/weighments")]
    [RequirePermission("INWARD", PermissionAction.Edit)]
    public async Task<ActionResult<ApiResponse<InwardWeighmentDto>>> AddWeighment(
        long inwardId,
        [FromBody] SaveInwardWeighmentRequestDto request,
        CancellationToken ct = default)
    {
        var result = await _inwardManager.AddWeighmentAsync(inwardId, request, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<InwardWeighmentDto>.Ok(result, "Weighment record added."));
    }

    /// <summary>
    /// Cancels an inward entry (allowed only when no active lots exist).
    /// </summary>
    [HttpPatch("{inwardId:long}/cancel")]
    [RequirePermission("INWARD", PermissionAction.Cancel)]
    public async Task<ActionResult<ApiResponse<InwardDto>>> Cancel(
        long inwardId,
        [FromBody] CancelInwardRequestDto request,
        CancellationToken ct = default)
    {
        var result = await _inwardManager.CancelAsync(inwardId, request, ct);
        return Ok(ApiResponse<InwardDto>.Ok(result, $"Inward {result.InwardNo} cancelled."));
    }
}
