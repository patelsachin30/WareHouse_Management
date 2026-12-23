using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class DashboardController : ControllerBase
{
    private readonly IDashboardManager _dashboardManager;

    public DashboardController(IDashboardManager dashboardManager)
    {
        _dashboardManager = dashboardManager;
    }

    /// <summary>
    /// Returns the 8 live dashboard KPI widgets queried from PostgreSQL for the authenticated organization.
    /// </summary>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(ApiResponse<DashboardSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<DashboardSummaryDto>>> GetSummary(CancellationToken cancellationToken)
    {
        var summary = await _dashboardManager.GetSummaryAsync(cancellationToken);
        return Ok(ApiResponse<DashboardSummaryDto>.Ok(summary));
    }

    /// <summary>
    /// Returns real PostgreSQL datasets for commodity stock, 6-month inward/outward flow, and warehouse capacity charts.
    /// </summary>
    [HttpGet("charts")]
    [ProducesResponseType(typeof(ApiResponse<DashboardChartsDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<DashboardChartsDto>>> GetCharts(CancellationToken cancellationToken)
    {
        var charts = await _dashboardManager.GetChartsAsync(cancellationToken);
        return Ok(ApiResponse<DashboardChartsDto>.Ok(charts));
    }

    /// <summary>
    /// Returns combined dashboard summary KPIs and Chart.js datasets in a single call.
    /// </summary>
    [HttpGet("overview")]
    [ProducesResponseType(typeof(ApiResponse<DashboardOverviewDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<DashboardOverviewDto>>> GetOverview(CancellationToken cancellationToken)
    {
        var overview = await _dashboardManager.GetOverviewAsync(cancellationToken);
        return Ok(ApiResponse<DashboardOverviewDto>.Ok(overview));
    }
}
