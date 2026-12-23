namespace GrainStockPro.Api.Common;

public sealed class DatabaseSettings
{
    public const string SectionName = "Database";

    public int CommandTimeoutSeconds { get; init; } = 30;
    public int MaxPoolSize { get; init; } = 50;
}
