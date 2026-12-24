using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Managers.Interfaces;

public interface IUnitManager
{
    Task<PagedResult<UnitDto>> GetPagedAsync(string? search, bool? isActive, int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<LookupItemDto>> GetLookupAsync(CancellationToken ct = default);
    Task<UnitDto> GetByIdAsync(long id, CancellationToken ct = default);
    Task<UnitDto> CreateAsync(SaveUnitRequestDto request, CancellationToken ct = default);
    Task<UnitDto> UpdateAsync(long id, SaveUnitRequestDto request, CancellationToken ct = default);
    Task<UnitDto> UpdateStatusAsync(long id, bool isActive, CancellationToken ct = default);
}

public interface IGrainManager
{
    Task<PagedResult<GrainDto>> GetPagedAsync(string? search, bool? isActive, int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<LookupItemDto>> GetLookupAsync(CancellationToken ct = default);
    Task<string> GetNextCodeAsync(CancellationToken ct = default);
    Task<GrainDto> GetByIdAsync(long id, CancellationToken ct = default);
    Task<GrainDto> CreateAsync(SaveGrainRequestDto request, CancellationToken ct = default);
    Task<GrainDto> UpdateAsync(long id, SaveGrainRequestDto request, CancellationToken ct = default);
    Task<GrainDto> UpdateStatusAsync(long id, bool isActive, CancellationToken ct = default);
}

public interface IWarehouseManager
{
    Task<PagedResult<WarehouseDto>> GetPagedAsync(string? search, bool? isActive, int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<LookupItemDto>> GetLookupAsync(CancellationToken ct = default);
    Task<string> GetNextCodeAsync(CancellationToken ct = default);
    Task<WarehouseDto> GetByIdAsync(long id, CancellationToken ct = default);
    Task<WarehouseDto> CreateAsync(SaveWarehouseRequestDto request, CancellationToken ct = default);
    Task<WarehouseDto> UpdateAsync(long id, SaveWarehouseRequestDto request, CancellationToken ct = default);
    Task<WarehouseDto> UpdateStatusAsync(long id, bool isActive, CancellationToken ct = default);
}

public interface IGodownManager
{
    Task<PagedResult<GodownDto>> GetPagedAsync(string? search, long? warehouseId, bool? isActive, int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<LookupItemDto>> GetLookupAsync(long? warehouseId, CancellationToken ct = default);
    Task<string> GetNextCodeAsync(long warehouseId, CancellationToken ct = default);
    Task<GodownDto> GetByIdAsync(long id, CancellationToken ct = default);
    Task<GodownDto> CreateAsync(SaveGodownRequestDto request, CancellationToken ct = default);
    Task<GodownDto> UpdateAsync(long id, SaveGodownRequestDto request, CancellationToken ct = default);
    Task<GodownDto> UpdateStatusAsync(long id, bool isActive, CancellationToken ct = default);
}

public interface IStackManager
{
    Task<PagedResult<StackDto>> GetPagedAsync(string? search, long? warehouseId, long? godownId, bool? isActive, int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<LookupItemDto>> GetLookupAsync(long? godownId, CancellationToken ct = default);
    Task<string> GetNextCodeAsync(long godownId, CancellationToken ct = default);
    Task<StackDto> GetByIdAsync(long id, CancellationToken ct = default);
    Task<StackDto> CreateAsync(SaveStackRequestDto request, CancellationToken ct = default);
    Task<StackDto> UpdateAsync(long id, SaveStackRequestDto request, CancellationToken ct = default);
    Task<StackDto> UpdateStatusAsync(long id, bool isActive, CancellationToken ct = default);
}

public interface ITraderManager
{
    Task<PagedResult<TraderDto>> GetPagedAsync(string? search, string? traderType, bool? isActive, int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<LookupItemDto>> GetLookupAsync(CancellationToken ct = default);
    Task<string> GetNextCodeAsync(string? traderType, CancellationToken ct = default);
    Task<TraderDto> GetByIdAsync(long id, CancellationToken ct = default);
    Task<TraderDto> CreateAsync(SaveTraderRequestDto request, CancellationToken ct = default);
    Task<TraderDto> UpdateAsync(long id, SaveTraderRequestDto request, CancellationToken ct = default);
    Task<TraderDto> UpdateStatusAsync(long id, bool isActive, CancellationToken ct = default);
}
