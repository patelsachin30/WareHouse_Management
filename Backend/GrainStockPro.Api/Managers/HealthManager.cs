using System.Reflection;
using System.Runtime.InteropServices;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

/// <summary>
/// Manager layer for system and database connectivity checks.
/// Demonstrates the Controller -> Manager -> DBHelper pattern.
/// </summary>
public sealed class HealthManager : IHealthManager
{
    private readonly IDbHelper _dbHelper;
    private readonly IWebHostEnvironment _environment;

    public HealthManager(IDbHelper dbHelper, IWebHostEnvironment environment)
    {
        _dbHelper = dbHelper;
        _environment = environment;
    }

    public HealthStatusDto GetApiHealth()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

        return new HealthStatusDto
        {
            Application = "GrainStock Pro API",
            Status = "Healthy",
            Environment = _environment.EnvironmentName,
            Framework = RuntimeInformation.FrameworkDescription,
            Version = version,
            ServerTimeUtc = DateTimeOffset.UtcNow
        };
    }

    public async Task<DatabaseHealthDto> CheckDatabaseHealthAsync(CancellationToken cancellationToken = default)
    {
        var (isConnected, serverVersion, errorMessage) = await _dbHelper.TestConnectionAsync(cancellationToken);

        return new DatabaseHealthDto
        {
            IsConnected = isConnected,
            ServerVersion = serverVersion,
            Message = isConnected
                ? "PostgreSQL connection succeeded."
                : $"PostgreSQL unavailable: {errorMessage}",
            CheckedAtUtc = DateTimeOffset.UtcNow
        };
    }
}
