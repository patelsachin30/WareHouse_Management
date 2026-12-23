using GrainStockPro.Api.DTOs;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GrainStockPro.Api.Reports;

/// <summary>
/// Renders any of the 12 tabular GrainStock Pro reports into a clean landscape A4 PDF via QuestPDF.
/// </summary>
public static class TabularReportPdfGenerator
{
    private const string BrandGreen = "#14532D";
    private const string BorderGray = "#CBD5E1";
    private const string MutedText = "#475569";

    public static byte[] Generate(ReportTableResultDto report, string organizationName)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontSize(8).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(info =>
                        {
                            info.Item().Text(organizationName).FontSize(11).Bold().FontColor(BrandGreen);
                            info.Item().Text(report.Title).FontSize(15).Bold();
                            info.Item().Text(report.FilterSummary).FontSize(7.5f).FontColor(MutedText);
                        });
                        row.ConstantItem(170).AlignRight().Column(meta =>
                        {
                            meta.Item().AlignRight().Text("GrainStock Pro Reports").FontSize(8).SemiBold().FontColor(BrandGreen);
                            meta.Item().AlignRight().Text($"Records: {report.TotalCount}").FontSize(8);
                            meta.Item().AlignRight().Text($"Generated: {report.GeneratedAtUtc:dd MMM yyyy HH:mm} UTC").FontSize(7.5f).FontColor(MutedText);
                        });
                    });
                    col.Item().PaddingTop(6).LineHorizontal(1.5f).LineColor(BrandGreen);
                });

                page.Content().PaddingVertical(10).Element(c =>
                {
                    if (report.Rows.Count == 0)
                    {
                        c.Padding(24).AlignCenter().Text("No records matched the selected filters.").FontSize(10).FontColor(MutedText);
                        return;
                    }

                    c.Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            foreach (var _ in report.Columns)
                            {
                                cols.RelativeColumn();
                            }
                        });

                        table.Header(h =>
                        {
                            foreach (var colName in report.Columns)
                            {
                                h.Cell().Background(BrandGreen).PaddingVertical(5).PaddingHorizontal(4)
                                    .Text(colName).FontSize(7.5f).Bold().FontColor("#FFFFFF");
                            }
                        });

                        for (var r = 0; r < report.Rows.Count; r++)
                        {
                            var bg = r % 2 == 0 ? "#FFFFFF" : "#F8FAFC";
                            foreach (var val in report.Rows[r])
                            {
                                table.Cell().Background(bg).BorderBottom(0.4f).BorderColor(BorderGray)
                                    .PaddingVertical(4).PaddingHorizontal(4)
                                    .Text(val ?? string.Empty).FontSize(7.3f);
                            }
                        }
                    });
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span($"{report.Title}  |  Page ").FontSize(7.5f).FontColor(MutedText);
                    x.CurrentPageNumber().FontSize(7.5f).FontColor(MutedText);
                    x.Span(" of ").FontSize(7.5f).FontColor(MutedText);
                    x.TotalPages().FontSize(7.5f).FontColor(MutedText);
                });
            });
        }).GeneratePdf();
    }
}
