using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class BillingController : ControllerBase
{
    private readonly IBillingManager _manager;
    public BillingController(IBillingManager manager) => _manager = manager;

    [HttpGet("rate-configs")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<BillingRateConfigDto>>>> GetRateConfigs(CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<BillingRateConfigDto>>.Ok(await _manager.GetRateConfigsAsync(ct)));

    [HttpPost("rate-configs")]
    [RequirePermission("BILLING", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<BillingRateConfigDto>>> CreateRateConfig(
        [FromBody] SaveBillingRateConfigRequestDto request, CancellationToken ct = default)
        => StatusCode(StatusCodes.Status201Created,
            ApiResponse<BillingRateConfigDto>.Ok(await _manager.SaveRateConfigAsync(request, null, ct), "Billing rate config created."));

    [HttpPut("rate-configs/{configId:long}")]
    [RequirePermission("BILLING", PermissionAction.Edit)]
    public async Task<ActionResult<ApiResponse<BillingRateConfigDto>>> UpdateRateConfig(
        long configId, [FromBody] SaveBillingRateConfigRequestDto request, CancellationToken ct = default)
        => Ok(ApiResponse<BillingRateConfigDto>.Ok(await _manager.SaveRateConfigAsync(request, configId, ct), "Billing rate config updated."));

    [HttpPost("calculate-preview")]
    public async Task<ActionResult<ApiResponse<ChargeCalculationPreviewDto>>> PreviewCharge(
        [FromBody] CalculateChargeRequestDto request, CancellationToken ct = default)
        => Ok(ApiResponse<ChargeCalculationPreviewDto>.Ok(await _manager.PreviewChargeAsync(request, ct)));

    [HttpGet("charges")]
    public async Task<ActionResult<ApiResponse<PagedResult<StorageChargeDto>>>> GetCharges(
        [FromQuery] ChargeFilterDto filter, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<StorageChargeDto>>.Ok(await _manager.GetChargesAsync(filter, ct)));

    [HttpPost("charges")]
    [RequirePermission("BILLING", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<StorageChargeDto>>> CreateCharge(
        [FromBody] CalculateChargeRequestDto request, CancellationToken ct = default)
    {
        var result = await _manager.CreateChargeAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<StorageChargeDto>.Ok(result, $"Charge bill {result.ChargeNo} generated."));
    }

    [HttpPost("charges/{chargeId:long}/cancel")]
    [RequirePermission("BILLING", PermissionAction.Cancel)]
    public async Task<ActionResult<ApiResponse<StorageChargeDto>>> CancelCharge(
        long chargeId, [FromBody] CancelBillingItemRequestDto request, CancellationToken ct = default)
    {
        var result = await _manager.CancelChargeAsync(chargeId, request, ct);
        return Ok(ApiResponse<StorageChargeDto>.Ok(result, $"Charge bill {result.ChargeNo} cancelled and reversed."));
    }

    [HttpGet("payments")]
    public async Task<ActionResult<ApiResponse<PagedResult<PaymentDto>>>> GetPayments(
        [FromQuery] long? traderId, [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<PaymentDto>>.Ok(await _manager.GetPaymentsAsync(traderId, page, pageSize, ct)));

    [HttpPost("payments")]
    [RequirePermission("BILLING", PermissionAction.Create)]
    public async Task<ActionResult<ApiResponse<PaymentDto>>> RecordPayment(
        [FromBody] RecordPaymentRequestDto request, CancellationToken ct = default)
    {
        var result = await _manager.RecordPaymentAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<PaymentDto>.Ok(result, $"Payment {result.PaymentNo} recorded."));
    }

    [HttpPost("payments/{paymentId:long}/cancel")]
    [RequirePermission("BILLING", PermissionAction.Cancel)]
    public async Task<ActionResult<ApiResponse<PaymentDto>>> CancelPayment(
        long paymentId, [FromBody] CancelBillingItemRequestDto request, CancellationToken ct = default)
    {
        var result = await _manager.CancelPaymentAsync(paymentId, request, ct);
        return Ok(ApiResponse<PaymentDto>.Ok(result, $"Payment {result.PaymentNo} cancelled and reversed."));
    }

    [HttpPost("payments/{paymentId:long}/allocate")]
    [RequirePermission("BILLING", PermissionAction.Edit)]
    public async Task<ActionResult<ApiResponse<PaymentDto>>> AllocateAdvancePayment(
        long paymentId, [FromBody] AllocatePaymentRequestDto request, CancellationToken ct = default)
    {
        var result = await _manager.AllocateAdvancePaymentAsync(paymentId, request, ct);
        return Ok(ApiResponse<PaymentDto>.Ok(result, $"Advance payment {result.PaymentNo} allocated."));
    }

    [HttpGet("payments/{paymentId:long}/receipt-pdf")]
    [RequirePermission("BILLING", PermissionAction.Export)]
    public async Task<IActionResult> GetPaymentReceiptPdf(long paymentId, [FromQuery] bool download = false, CancellationToken ct = default)
    {
        var (pdfBytes, fileName) = await _manager.GeneratePaymentReceiptPdfAsync(paymentId, ct);
        if (download) return File(pdfBytes, "application/pdf", fileName);
        Response.Headers.Append("Content-Disposition", $"inline; filename=\"{fileName}\"");
        return File(pdfBytes, "application/pdf");
    }

    [HttpGet("trader-ledger")]
    public async Task<ActionResult<ApiResponse<PagedResult<TraderLedgerEntryDto>>>> GetTraderLedger(
        [FromQuery] long? traderId, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<TraderLedgerEntryDto>>.Ok(await _manager.GetTraderLedgerAsync(traderId, page, pageSize, ct)));

    [HttpGet("outstanding-summary")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<TraderOutstandingSummaryDto>>>> GetOutstandingSummary(CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<TraderOutstandingSummaryDto>>.Ok(await _manager.GetOutstandingSummaryAsync(ct)));
}
