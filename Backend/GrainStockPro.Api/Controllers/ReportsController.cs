using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class ReportsController : ControllerBase
{
    private readonly IReportManager _manager;
    public ReportsController(IReportManager manager) => _manager = manager;

    [HttpGet("catalog")]
    public ActionResult<ApiResponse<IReadOnlyList<ReportDefinitionDto>>> GetCatalog()
        => Ok(ApiResponse<IReadOnlyList<ReportDefinitionDto>>.Ok(_manager.GetCatalog()));

    [HttpGet("{reportKey}")]
    public async Task<ActionResult<ApiResponse<ReportTableResultDto>>> RunReport(
        string reportKey, [FromQuery] ReportFilterDto filter, CancellationToken ct = default)
        => Ok(ApiResponse<ReportTableResultDto>.Ok(await _manager.RunReportAsync(reportKey, filter, false, ct)));

    [HttpGet("{reportKey}/excel")]
    public async Task<IActionResult> ExportExcel(
        string reportKey, [FromQuery] ReportFilterDto filter, CancellationToken ct = default)
    {
        var (bytes, fileName) = await _manager.ExportExcelAsync(reportKey, filter, ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    [HttpGet("{reportKey}/pdf")]
    public async Task<IActionResult> ExportPdf(
        string reportKey, [FromQuery] ReportFilterDto filter, [FromQuery] bool download = false, CancellationToken ct = default)
    {
        var (bytes, fileName) = await _manager.ExportPdfAsync(reportKey, filter, ct);
        if (download) return File(bytes, "application/pdf", fileName);
        Response.Headers.Append("Content-Disposition", $"inline; filename=\"{fileName}\"");
        return File(bytes, "application/pdf");
    }
}
