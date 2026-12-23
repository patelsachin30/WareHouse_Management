using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Managers.Interfaces;

public interface IWarehouseReceiptManager
{
    Task<PagedResult<WarehouseReceiptDto>> GetPagedAsync(ReceiptFilterDto filter, CancellationToken ct = default);
    Task<IReadOnlyList<EligibleLotForReceiptDto>> GetEligibleLotsAsync(long? traderId, long? warehouseId, CancellationToken ct = default);
    Task<WarehouseReceiptDto> GetByIdAsync(long receiptId, CancellationToken ct = default);
    Task<WarehouseReceiptDto> CreateAsync(CreateWarehouseReceiptRequestDto request, CancellationToken ct = default);
    Task<(byte[] PdfBytes, string FileName)> GeneratePdfAsync(long receiptId, bool isReprint, CancellationToken ct = default);
    Task<WarehouseReceiptDto> RequestCancellationAsync(long receiptId, ReceiptCancellationRequestDto request, CancellationToken ct = default);
    Task<WarehouseReceiptDto> ApproveCancellationAsync(long receiptId, ReceiptApprovalDecisionDto request, CancellationToken ct = default);
    Task<WarehouseReceiptDto> RejectCancellationAsync(long receiptId, ReceiptApprovalDecisionDto request, CancellationToken ct = default);
}
