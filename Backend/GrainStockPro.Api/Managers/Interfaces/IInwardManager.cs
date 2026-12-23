using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Managers.Interfaces;

public interface IInwardManager
{
    Task<PagedResult<InwardDto>> GetPagedAsync(InwardFilterDto filter, CancellationToken ct = default);
    Task<IReadOnlyList<InwardDto>> GetReadyForLotsAsync(CancellationToken ct = default);
    Task<InwardDto> GetByIdAsync(long inwardId, CancellationToken ct = default);
    Task<InwardDto> CreateAsync(SaveInwardRequestDto request, CancellationToken ct = default);
    Task<InwardDto> UpdateAsync(long inwardId, SaveInwardRequestDto request, CancellationToken ct = default);
    Task<InwardDto> SubmitAsync(long inwardId, CancellationToken ct = default);
    Task<InwardWeighmentDto> AddWeighmentAsync(long inwardId, SaveInwardWeighmentRequestDto request, CancellationToken ct = default);
    Task<InwardDto> CancelAsync(long inwardId, CancelInwardRequestDto request, CancellationToken ct = default);
}
