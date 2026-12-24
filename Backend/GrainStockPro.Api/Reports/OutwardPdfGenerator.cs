using GrainStockPro.Api.DTOs;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GrainStockPro.Api.Reports;

/// <summary>
/// Generates printable A4 Outward Release Note and Outward Gate Pass PDFs using QuestPDF.
/// </summary>
public static class OutwardPdfGenerator
{
    private const string BrandGreen = "#14532D";
    private const string BrandAmber = "#92400E";
    private const string BorderGray = "#CBD5E1";
    private const string MutedText = "#475569";
    private const string DarkText = "#0F172A";

    public static byte[] GenerateOutwardNote(OutwardDto outward, OrganizationBrandingAssets? branding = null)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor(DarkText));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        if (branding?.LogoBytes is { Length: > 0 } logoBytes)
                        {
                            row.ConstantItem(50).Height(50).PaddingRight(10).Image(logoBytes).FitArea();
                        }
                        row.RelativeItem().Column(info =>
                        {
                            info.Item().Text(outward.WarehouseName).FontSize(16).Bold().FontColor(BrandGreen);
                            info.Item().Text(outward.OrganizationName).FontSize(9.5f).SemiBold();
                            if (!string.IsNullOrWhiteSpace(outward.WarehouseAddress))
                            {
                                info.Item().Text(outward.WarehouseAddress).FontSize(8.5f).FontColor(MutedText);
                            }
                        });
                        row.ConstantItem(175).AlignRight().Column(r =>
                        {
                            r.Item().AlignRight().Text("OUTWARD RELEASE ORDER").FontSize(11).Bold().FontColor(BrandGreen);
                            r.Item().AlignRight().Text(outward.OutwardNo).FontSize(10).Bold();
                            r.Item().AlignRight().Text($"Status: {outward.OutwardStatus} ({outward.ReleaseType})")
                                .FontSize(8).FontColor(outward.IsCancelled ? "#991B1B" : MutedText);
                        });
                    });
                    col.Item().PaddingTop(6).LineHorizontal(1.5f).LineColor(BrandGreen);
                });

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Border(1).BorderColor(BorderGray).Background("#F8FAFC").Padding(9).Column(left =>
                        {
                            left.Item().Text("TRADER & RECEIPT DETAILS").FontSize(8).Bold().FontColor(BrandGreen);
                            left.Item().PaddingTop(3).Text($"Trader: {outward.TraderName}").SemiBold();
                            if (!string.IsNullOrWhiteSpace(outward.TraderMobile)) left.Item().Text($"Mobile: {outward.TraderMobile}");
                            if (!string.IsNullOrWhiteSpace(outward.ReceiptNo)) left.Item().Text($"Receipt No: {outward.ReceiptNo}");
                            if (!string.IsNullOrWhiteSpace(outward.DeliveryOrderNo)) left.Item().Text($"DO No: {outward.DeliveryOrderNo}");
                        });
                        row.ConstantItem(12);
                        row.RelativeItem().Border(1).BorderColor(BorderGray).Background("#F8FAFC").Padding(9).Column(right =>
                        {
                            right.Item().Text("DISPATCH & VEHICLE DETAILS").FontSize(8).Bold().FontColor(BrandGreen);
                            right.Item().PaddingTop(3).Text($"Outward Date: {outward.OutwardDate:dd MMM yyyy}");
                            right.Item().Text($"Vehicle No: {outward.VehicleNo}").SemiBold();
                            right.Item().Text($"Driver: {outward.DriverName ?? "—"} ({outward.DriverMobile ?? "—"})");
                            if (!string.IsNullOrWhiteSpace(outward.GatePassNo)) right.Item().Text($"Gate Pass: {outward.GatePassNo}").SemiBold();
                        });
                    });

                    col.Item().PaddingTop(12).Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(22);
                            c.RelativeColumn(1.5f);
                            c.RelativeColumn(1.2f);
                            c.RelativeColumn(1.4f);
                            c.ConstantColumn(60);
                            c.ConstantColumn(80);
                        });

                        table.Header(h =>
                        {
                            void HC(string s, bool right = false)
                            {
                                var cell = h.Cell().Background(BrandGreen).Padding(5);
                                if (right) cell.AlignRight().Text(s).FontSize(8).Bold().FontColor("#FFFFFF");
                                else cell.Text(s).FontSize(8).Bold().FontColor("#FFFFFF");
                            }
                            HC("#"); HC("Lot Number"); HC("Grain"); HC("Godown / Stack"); HC("Bags", true); HC($"Qty ({outward.UnitCode})", true);
                        });

                        var i = 1;
                        foreach (var d in outward.Details)
                        {
                            var bg = i % 2 == 0 ? "#F8FAFC" : "#FFFFFF";
                            var displayBags = outward.OutwardStatus is "APPROVED" or "DISPATCHED" ? d.ReleasedBags : d.RequestedBags;
                            var displayWeight = outward.OutwardStatus is "APPROVED" or "DISPATCHED" ? d.ReleasedWeight : d.RequestedWeight;
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(BorderGray).Padding(5).Text(i.ToString()).FontSize(8.2f);
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(BorderGray).Padding(5).Text(d.LotNo).FontSize(8.2f).SemiBold();
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(BorderGray).Padding(5).Text(d.GrainName).FontSize(8.2f);
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(BorderGray).Padding(5).Text($"{d.GodownName} / {d.StackCode}").FontSize(8.2f);
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(BorderGray).Padding(5).AlignRight().Text(displayBags.ToString("N0")).FontSize(8.2f);
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(BorderGray).Padding(5).AlignRight().Text(displayWeight.ToString("N3")).FontSize(8.2f).SemiBold();
                            i++;
                        }

                        var totalLabel = outward.IsCancelled ? "TOTAL (CANCELLED):" : "TOTAL RELEASED:";
                        table.Cell().ColumnSpan(4).Background("#F0FDF4").BorderTop(1).BorderColor(BrandGreen).Padding(6).AlignRight().Text(totalLabel).Bold().FontColor(outward.IsCancelled ? "#DC2626" : BrandGreen);
                        table.Cell().Background("#F0FDF4").BorderTop(1).BorderColor(BrandGreen).Padding(6).AlignRight().Text(outward.TotalBags.ToString("N0")).Bold().FontColor(BrandGreen);
                        table.Cell().Background("#F0FDF4").BorderTop(1).BorderColor(BrandGreen).Padding(6).AlignRight().Text(outward.TotalNetWeight.ToString("N3")).Bold().FontColor(BrandGreen);
                    });

                    col.Item().PaddingTop(32).Row(row =>
                    {
                        row.RelativeItem().AlignBottom().Column(s => { s.Item().Height(32); s.Item().LineHorizontal(0.8f).LineColor(DarkText); s.Item().PaddingTop(4).Text("Received By (Trader / Driver)").FontSize(8.5f); });
                        row.ConstantItem(60);
                        row.RelativeItem().AlignBottom().Column(s =>
                        {
                            if (branding?.SignatureBytes is { Length: > 0 } sigBytes) s.Item().Height(32).AlignCenter().Image(sigBytes).FitArea();
                            else s.Item().Height(32);
                            s.Item().LineHorizontal(0.8f).LineColor(DarkText);
                            s.Item().PaddingTop(4).Text("Authorized Warehouse Officer").FontSize(8.5f);
                        });
                    });
                });

                var istNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330));
                page.Footer().AlignCenter().Text($"GrainStock Pro  |  {outward.OutwardNo}  |  Generated {istNow:dd MMM yyyy HH:mm} IST").FontSize(7.5f).FontColor(MutedText);
            });
        }).GeneratePdf();
    }

    public static byte[] GenerateGatePass(GatePassDto pass, OutwardDto outward, OrganizationBrandingAssets? branding = null)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor(DarkText));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        if (branding?.LogoBytes is { Length: > 0 } logoBytes)
                        {
                            row.ConstantItem(52).Height(52).PaddingRight(10).Image(logoBytes).FitArea();
                        }
                        row.RelativeItem().Column(info =>
                        {
                            info.Item().Text(pass.WarehouseName).FontSize(16).Bold().FontColor(BrandAmber);
                            if (!string.IsNullOrWhiteSpace(pass.WarehouseAddress))
                            {
                                info.Item().Text(pass.WarehouseAddress).FontSize(8.5f).FontColor(MutedText);
                            }
                        });
                        row.ConstantItem(180).AlignRight().Column(r =>
                        {
                            r.Item().AlignRight().Background("#FEF3C7").Border(1).BorderColor("#FCD34D")
                                .PaddingVertical(3).PaddingHorizontal(10)
                                .Text("OUTWARD GATE PASS").FontSize(9.5f).Bold().FontColor(BrandAmber);
                            r.Item().PaddingTop(4).AlignRight().Text(pass.GatePassNo).FontSize(11).Bold();
                        });
                    });
                    col.Item().PaddingTop(6).LineHorizontal(1.5f).LineColor(BrandAmber);
                });

                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Item().Border(1).BorderColor(BorderGray).Background("#FFFBEB").Padding(14).Column(box =>
                    {
                        box.Item().Text(t => { t.Span("Reference Outward No: ").SemiBold(); t.Span(pass.OutwardNo ?? outward.OutwardNo).Bold(); });
                        box.Item().PaddingTop(4).Text(t => { t.Span("Trader: ").SemiBold(); t.Span(pass.TraderName ?? outward.TraderName); });
                        box.Item().PaddingTop(4).Text(t => { t.Span("Vehicle Number: ").SemiBold(); t.Span(pass.VehicleNo).Bold(); });
                        box.Item().PaddingTop(4).Text(t => { t.Span("Driver Name / Mobile: ").SemiBold(); t.Span($"{pass.DriverName ?? "—"} / {pass.DriverMobile ?? "—"}"); });
                        box.Item().PaddingTop(4).Text(t => { t.Span("Total Bags Authorized: ").SemiBold(); t.Span(pass.TotalBags.ToString("N0")).Bold(); });
                        box.Item().PaddingTop(4).Text(t => { t.Span($"Total Weight Authorized: ").SemiBold(); t.Span($"{pass.TotalWeight:N3} {pass.UnitCode}").Bold(); });
                        var issuedOnIst = pass.IssuedOn.ToOffset(TimeSpan.FromMinutes(330));
                        box.Item().PaddingTop(4).Text(t => { t.Span("Issued On: ").SemiBold(); t.Span($"{issuedOnIst:dd MMM yyyy HH:mm} IST"); });
                        box.Item().PaddingTop(4).Text(t => { t.Span("Security Guard: ").SemiBold(); t.Span(pass.SecurityGuardName ?? "On-Duty Security"); });
                    });

                    col.Item().PaddingTop(14).Row(qrRow =>
                    {
                        qrRow.RelativeItem().AlignMiddle().Text($"Lots Cleared: {string.Join(", ", outward.Details.Select(d => $"{d.LotNo} ({d.StackCode}: {d.RequestedWeight:0.000} {pass.UnitCode})"))}").FontSize(9).FontColor(MutedText);
                        if (branding?.QrCodeBytes is { Length: > 0 } qrBytes)
                        {
                            qrRow.ConstantItem(16);
                            qrRow.ConstantItem(152).AlignCenter().Column(qrCol =>
                            {
                                qrCol.Item().AlignCenter().Width(140).Height(140).Border(0.5f).BorderColor(BorderGray).Padding(4).Image(qrBytes);
                                qrCol.Item().PaddingTop(3).AlignCenter().Text("Scan to verify").FontSize(8).SemiBold().FontColor(BrandAmber);
                            });
                        }
                    });

                    col.Item().PaddingTop(36).Row(row =>
                    {
                        row.RelativeItem().AlignBottom().Column(s => { s.Item().Height(32); s.Item().LineHorizontal(0.8f).LineColor(DarkText); s.Item().PaddingTop(4).Text("Driver Signature").FontSize(8.5f); });
                        row.ConstantItem(40);
                        row.RelativeItem().AlignBottom().Column(s => { s.Item().Height(32); s.Item().LineHorizontal(0.8f).LineColor(DarkText); s.Item().PaddingTop(4).Text("Security Officer").FontSize(8.5f); });
                        row.ConstantItem(40);
                        row.RelativeItem().AlignBottom().Column(s =>
                        {
                            if (branding?.SignatureBytes is { Length: > 0 } sigBytes) s.Item().Height(32).AlignCenter().Image(sigBytes).FitArea();
                            else s.Item().Height(32);
                            s.Item().LineHorizontal(0.8f).LineColor(DarkText);
                            s.Item().PaddingTop(4).Text("Warehouse Manager").FontSize(8.5f);
                        });
                    });
                });

                var gpIstNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330));
                page.Footer().AlignCenter().Text($"GrainStock Pro Security Gate Pass  |  {pass.GatePassNo}  |  Printed {gpIstNow:dd MMM yyyy HH:mm} IST").FontSize(8).FontColor(MutedText);
            });
        }).GeneratePdf();
    }
}
