using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public sealed class HealthController : ControllerBase
{
    private readonly IHealthManager _healthManager;

    public HealthController(IHealthManager healthManager)
    {
        _healthManager = healthManager;
    }

    /// <summary>
    /// Returns the operational status of the GrainStock Pro API.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<HealthStatusDto>), StatusCodes.Status200OK)]
    public ActionResult<ApiResponse<HealthStatusDto>> GetHealth()
    {
        var status = _healthManager.GetApiHealth();
        return Ok(ApiResponse<HealthStatusDto>.Ok(status, "GrainStock Pro API is running."));
    }

    /// <summary>
    /// Checks connectivity to the configured PostgreSQL database using Dapper.
    /// </summary>
    [HttpGet("db")]
    [ProducesResponseType(typeof(ApiResponse<DatabaseHealthDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<DatabaseHealthDto>), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ApiResponse<DatabaseHealthDto>>> CheckDatabase(CancellationToken cancellationToken)
    {
        var result = await _healthManager.CheckDatabaseHealthAsync(cancellationToken);

        if (result.IsConnected)
        {
            return Ok(ApiResponse<DatabaseHealthDto>.Ok(result, "Database connection is healthy."));
        }

        return StatusCode(
            StatusCodes.Status503ServiceUnavailable,
            ApiResponse<DatabaseHealthDto>.Fail(result.Message ?? "Database connection failed.", null));
    }
}
