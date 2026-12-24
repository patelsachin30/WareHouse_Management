using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class TradersController : ControllerBase
{
    private readonly ITraderManager _manager;
    public TradersController(ITraderManager manager) => _manager = manager;

    [HttpGet]
    [RequirePermission("MASTERS", PermissionAction.View)]
    public async Task<ActionResult<ApiResponse<PagedResult<TraderDto>>>> GetPaged(
        [FromQuery] string? search, [FromQuery] string? traderType, [FromQuery] bool? isActive,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<TraderDto>>.Ok(await _manager.GetPagedAsync(search, traderType, isActive, page, pageSize, ct)));

    [HttpGet("lookup")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LookupItemDto>>>> GetLookup(CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<LookupItemDto>>.Ok(await _manager.GetLookupAsync(ct)));

    [HttpGet("next-code")]
    [RequirePermission("MASTERS", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<string>>> GetNextCode([FromQuery] string? traderType = "TRADER", CancellationToken ct = default)
        => Ok(ApiResponse<string>.Ok(await _manager.GetNextCodeAsync(traderType, ct)));

    [HttpGet("{id:long}")]
    [RequirePermission("MASTERS", PermissionAction.View)]
    public async Task<ActionResult<ApiResponse<TraderDto>>> GetById(long id, CancellationToken ct = default)
        => Ok(ApiResponse<TraderDto>.Ok(await _manager.GetByIdAsync(id, ct)));

    [HttpPost]
    [RequirePermission("MASTERS", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<TraderDto>>> Create([FromBody] SaveTraderRequestDto request, CancellationToken ct = default)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<TraderDto>.Ok(await _manager.CreateAsync(request, ct), "Trader created successfully."));

    [HttpPut("{id:long}")]
    [RequirePermission("MASTERS", PermissionAction.Edit)]
    public async Task<ActionResult<ApiResponse<TraderDto>>> Update(long id, [FromBody] SaveTraderRequestDto request, CancellationToken ct = default)
        => Ok(ApiResponse<TraderDto>.Ok(await _manager.UpdateAsync(id, request, ct), "Trader updated successfully."));

    [HttpPatch("{id:long}/status")]
    [RequirePermission("MASTERS", PermissionAction.Delete)]
    public async Task<ActionResult<ApiResponse<TraderDto>>> UpdateStatus(long id, [FromBody] MasterStatusRequestDto request, CancellationToken ct = default)
        => Ok(ApiResponse<TraderDto>.Ok(await _manager.UpdateStatusAsync(id, request.IsActive, ct), "Trader status updated."));
}
