using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class UnitsController : ControllerBase
{
    private readonly IUnitManager _manager;
    public UnitsController(IUnitManager manager) => _manager = manager;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<UnitDto>>>> GetPaged(
        [FromQuery] string? search, [FromQuery] bool? isActive,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<UnitDto>>.Ok(await _manager.GetPagedAsync(search, isActive, page, pageSize, ct)));

    [HttpGet("lookup")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LookupItemDto>>>> GetLookup(CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<LookupItemDto>>.Ok(await _manager.GetLookupAsync(ct)));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<ApiResponse<UnitDto>>> GetById(long id, CancellationToken ct = default)
        => Ok(ApiResponse<UnitDto>.Ok(await _manager.GetByIdAsync(id, ct)));

    [HttpPost]
    [RequirePermission("MASTERS", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<UnitDto>>> Create([FromBody] SaveUnitRequestDto request, CancellationToken ct = default)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<UnitDto>.Ok(await _manager.CreateAsync(request, ct), "Unit created successfully."));

    [HttpPut("{id:long}")]
    [RequirePermission("MASTERS", PermissionAction.Edit)]
    public async Task<ActionResult<ApiResponse<UnitDto>>> Update(long id, [FromBody] SaveUnitRequestDto request, CancellationToken ct = default)
        => Ok(ApiResponse<UnitDto>.Ok(await _manager.UpdateAsync(id, request, ct), "Unit updated successfully."));

    [HttpPatch("{id:long}/status")]
    [RequirePermission("MASTERS", PermissionAction.Delete)]
    public async Task<ActionResult<ApiResponse<UnitDto>>> UpdateStatus(long id, [FromBody] MasterStatusRequestDto request, CancellationToken ct = default)
        => Ok(ApiResponse<UnitDto>.Ok(await _manager.UpdateStatusAsync(id, request.IsActive, ct), "Unit status updated."));
}
