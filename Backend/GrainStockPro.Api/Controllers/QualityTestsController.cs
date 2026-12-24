using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/quality-tests")]
[Authorize]
public sealed class QualityTestsController : ControllerBase
{
    private readonly IQualityTestManager _manager;
    public QualityTestsController(IQualityTestManager manager) => _manager = manager;

    [HttpGet]
    [RequirePermission("QUALITY", PermissionAction.View)]
    public async Task<ActionResult<ApiResponse<PagedResult<QualityTestDto>>>> GetPaged(
        [FromQuery] QualityTestFilterDto filter, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<QualityTestDto>>.Ok(await _manager.GetPagedAsync(filter, ct)));

    [HttpGet("{id:long}")]
    [RequirePermission("QUALITY", PermissionAction.View)]
    public async Task<ActionResult<ApiResponse<QualityTestDto>>> GetById(long id, CancellationToken ct = default)
        => Ok(ApiResponse<QualityTestDto>.Ok(await _manager.GetByIdAsync(id, ct)));

    [HttpPost]
    [RequirePermission("QUALITY", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<QualityTestDto>>> Create(
        [FromBody] SaveQualityTestRequestDto request, CancellationToken ct = default)
    {
        var result = await _manager.CreateAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<QualityTestDto>.Ok(result, $"Quality inspection {result.TestNo} recorded."));
    }
}
