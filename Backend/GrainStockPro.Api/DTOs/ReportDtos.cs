namespace GrainStockPro.Api.DTOs;

public sealed class ReportDefinitionDto
{
    public string ReportKey { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
}

public sealed class ReportFilterDto
{
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public long? TraderId { get; init; }
    public long? WarehouseId { get; init; }
    public long? GrainId { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed class ReportTableResultDto
{
    public string ReportKey { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string FilterSummary { get; init; } = string.Empty;
    public IReadOnlyList<string> Columns { get; init; } = [];
    public IReadOnlyList<IReadOnlyList<string>> Rows { get; init; } = [];
    public int TotalCount { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public DateTimeOffset GeneratedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}
