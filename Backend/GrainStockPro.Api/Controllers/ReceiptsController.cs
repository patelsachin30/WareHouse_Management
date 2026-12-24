using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class ReceiptsController : ControllerBase
{
    private readonly IWarehouseReceiptManager _manager;
    public ReceiptsController(IWarehouseReceiptManager manager) => _manager = manager;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<WarehouseReceiptDto>>>> GetPaged(
        [FromQuery] ReceiptFilterDto filter, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<WarehouseReceiptDto>>.Ok(await _manager.GetPagedAsync(filter, ct)));

    [HttpGet("eligible-lots")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<EligibleLotForReceiptDto>>>> GetEligibleLots(
        [FromQuery] long? traderId, [FromQuery] long? warehouseId, CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<EligibleLotForReceiptDto>>.Ok(await _manager.GetEligibleLotsAsync(traderId, warehouseId, ct)));

    [HttpGet("{receiptId:long}")]
    public async Task<ActionResult<ApiResponse<WarehouseReceiptDto>>> GetById(long receiptId, CancellationToken ct = default)
        => Ok(ApiResponse<WarehouseReceiptDto>.Ok(await _manager.GetByIdAsync(receiptId, ct)));

    [HttpPost]
    [RequirePermission("RECEIPTS", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<WarehouseReceiptDto>>> Create(
        [FromBody] CreateWarehouseReceiptRequestDto request, CancellationToken ct = default)
    {
        var result = await _manager.CreateAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<WarehouseReceiptDto>.Ok(result, $"Warehouse Receipt {result.ReceiptNo} issued."));
    }

    /// <summary>
    /// Generates printable A4 QuestPDF document (inline for print preview, attachment for download).
    /// Set reprint=true for duplicate copy stamp &amp; audit logging.
    /// </summary>
    [HttpGet("{receiptId:long}/pdf")]
    [RequirePermission("RECEIPTS", PermissionAction.Export)]
    public async Task<IActionResult> GetPdf(
        long receiptId,
        [FromQuery] bool download = false,
        [FromQuery] bool reprint = false,
        CancellationToken ct = default)
    {
        var (pdfBytes, fileName) = await _manager.GeneratePdfAsync(receiptId, reprint, ct);
        if (download)
        {
            return File(pdfBytes, "application/pdf", fileName);
        }

        Response.Headers.Append("Content-Disposition", $"inline; filename=\"{fileName}\"");
        return File(pdfBytes, "application/pdf");
    }

    [HttpPost("{receiptId:long}/request-cancellation")]
    [RequirePermission("RECEIPTS", PermissionAction.Cancel)]
    public async Task<ActionResult<ApiResponse<WarehouseReceiptDto>>> RequestCancellation(
        long receiptId, [FromBody] ReceiptCancellationRequestDto request, CancellationToken ct = default)
    {
        var result = await _manager.RequestCancellationAsync(receiptId, request, ct);
        return Ok(ApiResponse<WarehouseReceiptDto>.Ok(result, "Cancellation request submitted for admin approval."));
    }

    [HttpPost("{receiptId:long}/approve-cancellation")]
    [RequirePermission("RECEIPTS", PermissionAction.Approve)]
    public async Task<ActionResult<ApiResponse<WarehouseReceiptDto>>> ApproveCancellation(
        long receiptId, [FromBody] ReceiptApprovalDecisionDto request, CancellationToken ct = default)
    {
        var result = await _manager.ApproveCancellationAsync(receiptId, request, ct);
        return Ok(ApiResponse<WarehouseReceiptDto>.Ok(result, $"Receipt {result.ReceiptNo} cancellation approved."));
    }

    [HttpPost("{receiptId:long}/reject-cancellation")]
    [RequirePermission("RECEIPTS", PermissionAction.Approve)]
    public async Task<ActionResult<ApiResponse<WarehouseReceiptDto>>> RejectCancellation(
        long receiptId, [FromBody] ReceiptApprovalDecisionDto request, CancellationToken ct = default)
    {
        var result = await _manager.RejectCancellationAsync(receiptId, request, ct);
        return Ok(ApiResponse<WarehouseReceiptDto>.Ok(result, "Cancellation request rejected."));
    }
}
