using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class LotsController : ControllerBase
{
    private readonly ILotManager _manager;
    public LotsController(ILotManager manager) => _manager = manager;

    /// <summary>
    /// Searches the Lot Register with filters: Trader, Grain, Warehouse, Godown, Stack, LotNo, Date Range, Status.
    /// </summary>
    [HttpGet]
    [RequirePermission("LOTS", PermissionAction.View)]
    public async Task<ActionResult<ApiResponse<PagedResult<LotDto>>>> GetPaged(
        [FromQuery] LotFilterDto filter, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<LotDto>>.Ok(await _manager.GetPagedAsync(filter, ct)));

    /// <summary>
    /// Gets full lot details including allocation history and linked quality inspections.
    /// </summary>
    [HttpGet("{lotId:long}")]
    public async Task<ActionResult<ApiResponse<LotDto>>> GetById(long lotId, CancellationToken ct = default)
        => Ok(ApiResponse<LotDto>.Ok(await _manager.GetByIdAsync(lotId, ct)));

    /// <summary>
    /// Gets complete godown/stack allocation history for a lot.
    /// </summary>
    [HttpGet("{lotId:long}/allocations")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LotAllocationDto>>>> GetAllocations(long lotId, CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<LotAllocationDto>>.Ok(await _manager.GetAllocationHistoryAsync(lotId, ct)));

    /// <summary>
    /// Creates a new lot from a submitted inward entry (auto-generating GW-YYYY-000001)
    /// and optionally allocates it to one or more godowns/stacks atomically.
    /// </summary>
    [HttpPost]
    [RequirePermission("LOTS", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<LotDto>>> Create(
        [FromBody] CreateLotRequestDto request, CancellationToken ct = default)
    {
        var result = await _manager.CreateAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<LotDto>.Ok(result, $"Lot {result.LotNo} created successfully."));
    }

    /// <summary>
    /// Allocates remaining unallocated quantity of a lot across one or more godowns and stacks,
    /// validating stack &amp; godown capacity and posting immutable Stock_Ledger entries.
    /// </summary>
    [HttpPost("{lotId:long}/allocate")]
    [RequirePermission("LOTS", PermissionAction.Edit)]
    public async Task<ActionResult<ApiResponse<LotDto>>> Allocate(
        long lotId, [FromBody] AllocateLotRequestDto request, CancellationToken ct = default)
    {
        var result = await _manager.AllocateAsync(lotId, request, ct);
        return Ok(ApiResponse<LotDto>.Ok(result, $"Stock allocated for lot {result.LotNo}."));
    }
}
