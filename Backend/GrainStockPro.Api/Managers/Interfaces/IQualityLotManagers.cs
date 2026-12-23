using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Managers.Interfaces;

public interface IQualityTestManager
{
    Task<PagedResult<QualityTestDto>> GetPagedAsync(QualityTestFilterDto filter, CancellationToken ct = default);
    Task<QualityTestDto> GetByIdAsync(long id, CancellationToken ct = default);
    Task<QualityTestDto> CreateAsync(SaveQualityTestRequestDto request, CancellationToken ct = default);
}

public interface ILotManager
{
    Task<PagedResult<LotDto>> GetPagedAsync(LotFilterDto filter, CancellationToken ct = default);
    Task<LotDto> GetByIdAsync(long lotId, CancellationToken ct = default);
    Task<LotDto> CreateAsync(CreateLotRequestDto request, CancellationToken ct = default);
    Task<LotDto> AllocateAsync(long lotId, AllocateLotRequestDto request, CancellationToken ct = default);
    Task<IReadOnlyList<LotAllocationDto>> GetAllocationHistoryAsync(long lotId, CancellationToken ct = default);
}
