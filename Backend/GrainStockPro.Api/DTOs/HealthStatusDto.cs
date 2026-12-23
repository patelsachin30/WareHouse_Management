namespace GrainStockPro.Api.DTOs;

public sealed class HealthStatusDto
{
    public string Application { get; init; } = "GrainStock Pro API";
    public string Status { get; init; } = "Healthy";
    public string Environment { get; init; } = string.Empty;
    public string Framework { get; init; } = string.Empty;
    public string Version { get; init; } = "1.0.0";
    public DateTimeOffset ServerTimeUtc { get; init; } = DateTimeOffset.UtcNow;
}

public sealed class DatabaseHealthDto
{
    public bool IsConnected { get; init; }
    public string Provider { get; init; } = "PostgreSQL (Npgsql + Dapper)";
    public string? ServerVersion { get; init; }
    public string? Message { get; init; }
    public DateTimeOffset CheckedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}
