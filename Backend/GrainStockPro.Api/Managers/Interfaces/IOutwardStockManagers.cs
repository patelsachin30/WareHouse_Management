using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Managers.Interfaces;

public interface IStockManager
{
    Task<IReadOnlyList<StockSummaryItemDto>> GetStockSummaryAsync(StockSummaryFilterDto filter, CancellationToken ct = default);
    Task<PagedResult<StockLedgerEntryDto>> GetLedgerAsync(StockLedgerFilterDto filter, CancellationToken ct = default);
    Task<PagedResult<StackTransferDto>> GetTransfersAsync(int page = 1, int pageSize = 15, CancellationToken ct = default);
    Task<StackTransferDto> TransferStackAsync(CreateStackTransferRequestDto request, CancellationToken ct = default);
}

public interface IOutwardManager
{
    Task<PagedResult<OutwardDto>> GetPagedAsync(OutwardFilterDto filter, CancellationToken ct = default);
    Task<IReadOnlyList<AvailableLotAllocationDto>> GetAvailableAllocationsAsync(long traderId, long? warehouseId, CancellationToken ct = default);
    Task<OutwardDto> GetByIdAsync(long outwardId, CancellationToken ct = default);
    Task<OutwardDto> CreateAsync(CreateOutwardRequestDto request, CancellationToken ct = default);
    Task<OutwardDto> ApproveAsync(long outwardId, CancellationToken ct = default);
    Task<GatePassDto> GenerateGatePassAsync(long outwardId, GenerateGatePassRequestDto request, CancellationToken ct = default);
    Task<OutwardDto> CancelAsync(long outwardId, CancelOutwardRequestDto request, CancellationToken ct = default);
    Task<(byte[] PdfBytes, string FileName)> GenerateOutwardPdfAsync(long outwardId, CancellationToken ct = default);
    Task<(byte[] PdfBytes, string FileName)> GenerateGatePassPdfAsync(long outwardId, CancellationToken ct = default);
}
