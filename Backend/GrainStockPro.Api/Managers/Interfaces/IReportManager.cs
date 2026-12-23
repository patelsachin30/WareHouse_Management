using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Managers.Interfaces;

public interface IReportManager
{
    IReadOnlyList<ReportDefinitionDto> GetCatalog();
    Task<ReportTableResultDto> RunReportAsync(string reportKey, ReportFilterDto filter, bool forExport = false, CancellationToken ct = default);
    Task<(byte[] Bytes, string FileName)> ExportExcelAsync(string reportKey, ReportFilterDto filter, CancellationToken ct = default);
    Task<(byte[] Bytes, string FileName)> ExportPdfAsync(string reportKey, ReportFilterDto filter, CancellationToken ct = default);
}
