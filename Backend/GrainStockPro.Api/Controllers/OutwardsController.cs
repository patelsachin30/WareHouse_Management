using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class OutwardsController : ControllerBase
{
    private readonly IOutwardManager _manager;
    public OutwardsController(IOutwardManager manager) => _manager = manager;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<OutwardDto>>>> GetPaged(
        [FromQuery] OutwardFilterDto filter, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<OutwardDto>>.Ok(await _manager.GetPagedAsync(filter, ct)));

    [HttpGet("available-allocations")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<AvailableLotAllocationDto>>>> GetAvailableAllocations(
        [FromQuery] long traderId, [FromQuery] long? warehouseId, CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<AvailableLotAllocationDto>>.Ok(await _manager.GetAvailableAllocationsAsync(traderId, warehouseId, ct)));

    [HttpGet("{outwardId:long}")]
    public async Task<ActionResult<ApiResponse<OutwardDto>>> GetById(long outwardId, CancellationToken ct = default)
        => Ok(ApiResponse<OutwardDto>.Ok(await _manager.GetByIdAsync(outwardId, ct)));

    [HttpPost]
    [RequirePermission("OUTWARD", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<OutwardDto>>> Create(
        [FromBody] CreateOutwardRequestDto request, CancellationToken ct = default)
    {
        var result = await _manager.CreateAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<OutwardDto>.Ok(result, $"Outward request {result.OutwardNo} saved (pending approval)."));
    }

    [HttpPost("{outwardId:long}/approve")]
    [RequirePermission("OUTWARD", PermissionAction.Approve)]
    public async Task<ActionResult<ApiResponse<OutwardDto>>> Approve(long outwardId, CancellationToken ct = default)
    {
        var result = await _manager.ApproveAsync(outwardId, ct);
        return Ok(ApiResponse<OutwardDto>.Ok(result, $"Outward {result.OutwardNo} approved and stock updated atomically."));
    }

    [HttpPost("{outwardId:long}/gate-pass")]
    [RequirePermission("OUTWARD", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<GatePassDto>>> GenerateGatePass(
        long outwardId, [FromBody] GenerateGatePassRequestDto request, CancellationToken ct = default)
    {
        var result = await _manager.GenerateGatePassAsync(outwardId, request, ct);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<GatePassDto>.Ok(result, $"Gate pass {result.GatePassNo} generated."));
    }

    [HttpPost("{outwardId:long}/cancel")]
    [RequirePermission("OUTWARD", PermissionAction.Cancel)]
    public async Task<ActionResult<ApiResponse<OutwardDto>>> Cancel(
        long outwardId, [FromBody] CancelOutwardRequestDto request, CancellationToken ct = default)
    {
        var result = await _manager.CancelAsync(outwardId, request, ct);
        return Ok(ApiResponse<OutwardDto>.Ok(result, $"Outward {result.OutwardNo} cancelled with reversal entries."));
    }

    [HttpGet("{outwardId:long}/pdf")]
    public async Task<IActionResult> GetOutwardPdf(long outwardId, [FromQuery] bool download = false, CancellationToken ct = default)
    {
        var (pdfBytes, fileName) = await _manager.GenerateOutwardPdfAsync(outwardId, ct);
        if (download) return File(pdfBytes, "application/pdf", fileName);
        Response.Headers.Append("Content-Disposition", $"inline; filename=\"{fileName}\"");
        return File(pdfBytes, "application/pdf");
    }

    [HttpGet("{outwardId:long}/gate-pass/pdf")]
    public async Task<IActionResult> GetGatePassPdf(long outwardId, [FromQuery] bool download = false, CancellationToken ct = default)
    {
        var (pdfBytes, fileName) = await _manager.GenerateGatePassPdfAsync(outwardId, ct);
        if (download) return File(pdfBytes, "application/pdf", fileName);
        Response.Headers.Append("Content-Disposition", $"inline; filename=\"{fileName}\"");
        return File(pdfBytes, "application/pdf");
    }
}
