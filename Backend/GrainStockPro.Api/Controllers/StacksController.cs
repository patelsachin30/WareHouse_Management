using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class StacksController : ControllerBase
{
    private readonly IStackManager _manager;
    public StacksController(IStackManager manager) => _manager = manager;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<StackDto>>>> GetPaged(
        [FromQuery] string? search, [FromQuery] long? warehouseId, [FromQuery] long? godownId,
        [FromQuery] bool? isActive, [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<StackDto>>.Ok(await _manager.GetPagedAsync(search, warehouseId, godownId, isActive, page, pageSize, ct)));

    [HttpGet("lookup")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LookupItemDto>>>> GetLookup([FromQuery] long? godownId, CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<LookupItemDto>>.Ok(await _manager.GetLookupAsync(godownId, ct)));

    [HttpGet("next-code")]
    [RequirePermission("MASTERS", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<string>>> GetNextCode([FromQuery] long godownId, CancellationToken ct = default)
        => Ok(ApiResponse<string>.Ok(await _manager.GetNextCodeAsync(godownId, ct)));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<ApiResponse<StackDto>>> GetById(long id, CancellationToken ct = default)
        => Ok(ApiResponse<StackDto>.Ok(await _manager.GetByIdAsync(id, ct)));

    [HttpPost]
    [RequirePermission("MASTERS", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<StackDto>>> Create([FromBody] SaveStackRequestDto request, CancellationToken ct = default)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<StackDto>.Ok(await _manager.CreateAsync(request, ct), "Stack created successfully."));

    [HttpPut("{id:long}")]
    [RequirePermission("MASTERS", PermissionAction.Edit)]
    public async Task<ActionResult<ApiResponse<StackDto>>> Update(long id, [FromBody] SaveStackRequestDto request, CancellationToken ct = default)
        => Ok(ApiResponse<StackDto>.Ok(await _manager.UpdateAsync(id, request, ct), "Stack updated successfully."));

    [HttpPatch("{id:long}/status")]
    [RequirePermission("MASTERS", PermissionAction.Delete)]
    public async Task<ActionResult<ApiResponse<StackDto>>> UpdateStatus(long id, [FromBody] MasterStatusRequestDto request, CancellationToken ct = default)
        => Ok(ApiResponse<StackDto>.Ok(await _manager.UpdateStatusAsync(id, request.IsActive, ct), "Stack status updated."));
}
