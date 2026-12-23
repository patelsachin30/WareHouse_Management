using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Managers.Interfaces;

public interface IDashboardManager
{
    Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);
    Task<DashboardChartsDto> GetChartsAsync(CancellationToken cancellationToken = default);
    Task<DashboardOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);
}
