using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Managers.Interfaces;

public interface IHealthManager
{
    HealthStatusDto GetApiHealth();
    Task<DatabaseHealthDto> CheckDatabaseHealthAsync(CancellationToken cancellationToken = default);
}
