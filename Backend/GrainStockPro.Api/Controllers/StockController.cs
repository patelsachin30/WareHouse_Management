using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class StockController : ControllerBase
{
    private readonly IStockManager _manager;
    public StockController(IStockManager manager) => _manager = manager;

    /// <summary>
    /// Returns live stock summary grouped by: trader | lot | warehouse | godown | stack.
    /// </summary>
    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StockSummaryItemDto>>>> GetSummary(
        [FromQuery] StockSummaryFilterDto filter, CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<StockSummaryItemDto>>.Ok(await _manager.GetStockSummaryAsync(filter, ct)));

    /// <summary>
    /// Returns paginated immutable Stock_Ledger movement history.
    /// </summary>
    [HttpGet("ledger")]
    public async Task<ActionResult<ApiResponse<PagedResult<StockLedgerEntryDto>>>> GetLedger(
        [FromQuery] StockLedgerFilterDto filter, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<StockLedgerEntryDto>>.Ok(await _manager.GetLedgerAsync(filter, ct)));
}
