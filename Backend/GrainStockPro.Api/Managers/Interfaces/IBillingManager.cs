using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Managers.Interfaces;

public interface IBillingManager
{
    Task<IReadOnlyList<BillingRateConfigDto>> GetRateConfigsAsync(CancellationToken ct = default);
    Task<BillingRateConfigDto> SaveRateConfigAsync(SaveBillingRateConfigRequestDto request, long? configId, CancellationToken ct = default);
    Task<ChargeCalculationPreviewDto> PreviewChargeAsync(CalculateChargeRequestDto request, CancellationToken ct = default);
    Task<PagedResult<StorageChargeDto>> GetChargesAsync(ChargeFilterDto filter, CancellationToken ct = default);
    Task<StorageChargeDto> CreateChargeAsync(CalculateChargeRequestDto request, CancellationToken ct = default);
    Task<StorageChargeDto> CancelChargeAsync(long chargeId, CancelBillingItemRequestDto request, CancellationToken ct = default);
    Task<PagedResult<PaymentDto>> GetPaymentsAsync(long? traderId, int page, int pageSize, CancellationToken ct = default);
    Task<PaymentDto> RecordPaymentAsync(RecordPaymentRequestDto request, CancellationToken ct = default);
    Task<PaymentDto> CancelPaymentAsync(long paymentId, CancelBillingItemRequestDto request, CancellationToken ct = default);
    Task<PaymentDto> AllocateAdvancePaymentAsync(long paymentId, AllocatePaymentRequestDto request, CancellationToken ct = default);
    Task<(byte[] PdfBytes, string FileName)> GeneratePaymentReceiptPdfAsync(long paymentId, CancellationToken ct = default);
    Task<PagedResult<TraderLedgerEntryDto>> GetTraderLedgerAsync(long? traderId, int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<TraderOutstandingSummaryDto>> GetOutstandingSummaryAsync(CancellationToken ct = default);
}
