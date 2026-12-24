using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class GrainsController : ControllerBase
{
    private readonly IGrainManager _manager;
    public GrainsController(IGrainManager manager) => _manager = manager;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<GrainDto>>>> GetPaged(
        [FromQuery] string? search, [FromQuery] bool? isActive,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<GrainDto>>.Ok(await _manager.GetPagedAsync(search, isActive, page, pageSize, ct)));

    [HttpGet("lookup")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LookupItemDto>>>> GetLookup(CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<LookupItemDto>>.Ok(await _manager.GetLookupAsync(ct)));

    [HttpGet("next-code")]
    [RequirePermission("MASTERS", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<string>>> GetNextCode(CancellationToken ct = default)
        => Ok(ApiResponse<string>.Ok(await _manager.GetNextCodeAsync(ct)));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<ApiResponse<GrainDto>>> GetById(long id, CancellationToken ct = default)
        => Ok(ApiResponse<GrainDto>.Ok(await _manager.GetByIdAsync(id, ct)));

    [HttpPost]
    [RequirePermission("MASTERS", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<GrainDto>>> Create([FromBody] SaveGrainRequestDto request, CancellationToken ct = default)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<GrainDto>.Ok(await _manager.CreateAsync(request, ct), "Grain commodity created successfully."));

    [HttpPut("{id:long}")]
    [RequirePermission("MASTERS", PermissionAction.Edit)]
    public async Task<ActionResult<ApiResponse<GrainDto>>> Update(long id, [FromBody] SaveGrainRequestDto request, CancellationToken ct = default)
        => Ok(ApiResponse<GrainDto>.Ok(await _manager.UpdateAsync(id, request, ct), "Grain commodity updated successfully."));

    [HttpPatch("{id:long}/status")]
    [RequirePermission("MASTERS", PermissionAction.Delete)]
    public async Task<ActionResult<ApiResponse<GrainDto>>> UpdateStatus(long id, [FromBody] MasterStatusRequestDto request, CancellationToken ct = default)
        => Ok(ApiResponse<GrainDto>.Ok(await _manager.UpdateStatusAsync(id, request.IsActive, ct), "Grain commodity status updated."));
}
