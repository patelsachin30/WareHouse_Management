using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class GodownsController : ControllerBase
{
    private readonly IGodownManager _manager;
    public GodownsController(IGodownManager manager) => _manager = manager;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<GodownDto>>>> GetPaged(
        [FromQuery] string? search, [FromQuery] long? warehouseId, [FromQuery] bool? isActive,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<GodownDto>>.Ok(await _manager.GetPagedAsync(search, warehouseId, isActive, page, pageSize, ct)));

    [HttpGet("lookup")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LookupItemDto>>>> GetLookup([FromQuery] long? warehouseId, CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<LookupItemDto>>.Ok(await _manager.GetLookupAsync(warehouseId, ct)));

    [HttpGet("next-code")]
    [RequirePermission("MASTERS", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<string>>> GetNextCode([FromQuery] long warehouseId, CancellationToken ct = default)
        => Ok(ApiResponse<string>.Ok(await _manager.GetNextCodeAsync(warehouseId, ct)));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<ApiResponse<GodownDto>>> GetById(long id, CancellationToken ct = default)
        => Ok(ApiResponse<GodownDto>.Ok(await _manager.GetByIdAsync(id, ct)));

    [HttpPost]
    [RequirePermission("MASTERS", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<GodownDto>>> Create([FromBody] SaveGodownRequestDto request, CancellationToken ct = default)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<GodownDto>.Ok(await _manager.CreateAsync(request, ct), "Godown created successfully."));

    [HttpPut("{id:long}")]
    [RequirePermission("MASTERS", PermissionAction.Edit)]
    public async Task<ActionResult<ApiResponse<GodownDto>>> Update(long id, [FromBody] SaveGodownRequestDto request, CancellationToken ct = default)
        => Ok(ApiResponse<GodownDto>.Ok(await _manager.UpdateAsync(id, request, ct), "Godown updated successfully."));

    [HttpPatch("{id:long}/status")]
    [RequirePermission("MASTERS", PermissionAction.Delete)]
    public async Task<ActionResult<ApiResponse<GodownDto>>> UpdateStatus(long id, [FromBody] MasterStatusRequestDto request, CancellationToken ct = default)
        => Ok(ApiResponse<GodownDto>.Ok(await _manager.UpdateStatusAsync(id, request.IsActive, ct), "Godown status updated."));
}
