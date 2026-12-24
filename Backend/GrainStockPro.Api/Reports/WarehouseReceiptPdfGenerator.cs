using GrainStockPro.Api.DTOs;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GrainStockPro.Api.Reports;

/// <summary>
/// Generates a professional printable A4 Warehouse Receipt PDF using QuestPDF.
/// </summary>
public static class WarehouseReceiptPdfGenerator
{
    private const string BrandGreen = "#14532D";
    private const string BrandGreenLight = "#F0FDF4";
    private const string BorderGray = "#CBD5E1";
    private const string MutedText = "#475569";
    private const string DarkText = "#0F172A";
    private const string CancelRed = "#991B1B";

    // Crisp vector warehouse emblem logo (renders offline without external image dependencies)
    private const string WarehouseLogoSvg = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">
          <rect width="64" height="64" rx="12" fill="#14532D"/>
          <path d="M10 30L32 14L54 30V52H10V30Z" fill="#FFFFFF" fill-opacity="0.16" stroke="#BBF7D0" stroke-width="2.5" stroke-linejoin="round"/>
          <rect x="20" y="34" width="24" height="18" rx="2" fill="#BBF7D0"/>
          <path d="M24 39H40M24 44H40M24 49H40" stroke="#14532D" stroke-width="2" stroke-linecap="round"/>
          <circle cx="32" cy="24" r="3" fill="#BBF7D0"/>
        </svg>
        """;

    public static byte[] Generate(WarehouseReceiptDto receipt, bool isReprint, OrganizationBrandingAssets? branding = null)
    {
        var copyLabel = receipt.IsCancelled
            ? "CANCELLED COPY"
            : isReprint
                ? "DUPLICATE / REPRINT"
                : "ORIGINAL COPY";

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor(DarkText));

                page.Header().Element(c => ComposeHeader(c, receipt, copyLabel, branding));
                page.Content().PaddingVertical(12).Element(c => ComposeContent(c, receipt, branding));
                page.Footer().Element(c => ComposeFooter(c, receipt));
            });
        }).GeneratePdf();
    }

    private static void ComposeHeader(IContainer container, WarehouseReceiptDto receipt, string copyLabel, OrganizationBrandingAssets? branding)
    {
        container.Column(col =>
        {
            col.Item().Row(row =>
            {
                // Logo (Custom uploaded PNG/JPEG if present, else default vector emblem)
                if (branding?.LogoBytes is { Length: > 0 } logoBytes)
                {
                    row.ConstantItem(56).Height(56).Image(logoBytes).FitArea();
                }
                else
                {
                    row.ConstantItem(52).Height(52).Svg(WarehouseLogoSvg);
                }

                // Warehouse Identity
                row.RelativeItem().PaddingLeft(12).Column(info =>
                {
                    info.Item().Text(receipt.WarehouseName)
                        .FontSize(16).Bold().FontColor(BrandGreen);
                    if (!string.IsNullOrWhiteSpace(receipt.OrganizationName))
                    {
                        info.Item().Text(receipt.OrganizationName)
                            .FontSize(9.5f).SemiBold().FontColor(DarkText);
                    }
                    if (!string.IsNullOrWhiteSpace(receipt.WarehouseAddress))
                    {
                        info.Item().Text(receipt.WarehouseAddress).FontSize(8.5f).FontColor(MutedText);
                    }
                    var licenseParts = new List<string>();
                    if (!string.IsNullOrWhiteSpace(receipt.WdraRegNo)) licenseParts.Add($"WDRA Reg: {receipt.WdraRegNo}");
                    if (!string.IsNullOrWhiteSpace(receipt.OrganizationGstin)) licenseParts.Add($"GSTIN: {receipt.OrganizationGstin}");
                    if (licenseParts.Count > 0)
                    {
                        info.Item().Text(string.Join("  |  ", licenseParts)).FontSize(8).FontColor(MutedText);
                    }
                });

                // Copy badge & Receipt title
                row.ConstantItem(150).AlignRight().Column(badgeCol =>
                {
                    badgeCol.Item().AlignRight().Background(receipt.IsCancelled ? "#FEE2E2" : BrandGreenLight)
                        .Border(1).BorderColor(receipt.IsCancelled ? "#FCA5A5" : "#86EFAC")
                        .PaddingVertical(3).PaddingHorizontal(8)
                        .Text(copyLabel)
                        .FontSize(8).Bold().FontColor(receipt.IsCancelled ? CancelRed : BrandGreen);

                    badgeCol.Item().PaddingTop(6).AlignRight().Text("WAREHOUSE RECEIPT")
                        .FontSize(11).Bold().FontColor(DarkText);
                    badgeCol.Item().AlignRight().Text(receipt.ReceiptType.Replace("_", " "))
                        .FontSize(8).FontColor(MutedText);
                });
            });

            col.Item().PaddingTop(8).LineHorizontal(1.5f).LineColor(BrandGreen);

            if (receipt.IsCancelled)
            {
                col.Item().PaddingTop(6).Background("#FEF2F2").Border(1).BorderColor("#FCA5A5")
                    .Padding(6).Text(t =>
                    {
                        t.Span("CANCELLED RECEIPT — ").Bold().FontColor(CancelRed);
                        t.Span(receipt.CancellationReason ?? "Approved cancellation.").FontColor(CancelRed);
                    });
            }
        });
    }

    private static void ComposeContent(IContainer container, WarehouseReceiptDto receipt, OrganizationBrandingAssets? branding)
    {
        container.Column(col =>
        {
            // Receipt Meta + Trader Details side-by-side
            col.Item().Row(row =>
            {
                row.RelativeItem().Border(1).BorderColor(BorderGray).Background("#F8FAFC").Padding(10).Column(left =>
                {
                    left.Item().Text("RECEIPT DETAILS").FontSize(8).Bold().FontColor(BrandGreen);
                    left.Item().PaddingTop(4).Text(t => { t.Span("Receipt Number: ").SemiBold(); t.Span(receipt.ReceiptNo).Bold(); });
                    left.Item().Text(t => { t.Span("Receipt Date: ").SemiBold(); t.Span(receipt.ReceiptDate.ToString("dd MMM yyyy")); });
                    left.Item().Text(t => { t.Span("Valid From: ").SemiBold(); t.Span(receipt.ValidFrom.ToString("dd MMM yyyy")); });
                    left.Item().Text(t =>
                    {
                        t.Span("Valid Until: ").SemiBold();
                        t.Span(receipt.ValidUntil.HasValue ? receipt.ValidUntil.Value.ToString("dd MMM yyyy") : "Open / As per policy");
                    });
                    left.Item().Text(t => { t.Span("Status: ").SemiBold(); t.Span($"{receipt.ReceiptStatus} ({receipt.ApprovalStatus})"); });
                });

                row.ConstantItem(12);

                row.RelativeItem().Border(1).BorderColor(BorderGray).Background("#F8FAFC").Padding(10).Column(right =>
                {
                    right.Item().Text("DEPOSITOR / TRADER DETAILS").FontSize(8).Bold().FontColor(BrandGreen);
                    right.Item().PaddingTop(4).Text(t => { t.Span("Trader Name: ").SemiBold(); t.Span(receipt.TraderName).Bold(); });
                    right.Item().Text(t => { t.Span("Trader Mobile: ").SemiBold(); t.Span(receipt.TraderMobile); });
                    right.Item().Text(t => { t.Span("Pledge Status: ").SemiBold(); t.Span(receipt.PledgeStatus); });
                    if (!string.IsNullOrWhiteSpace(receipt.InsurancePolicyNo))
                    {
                        right.Item().Text(t => { t.Span("Insurance Policy: ").SemiBold(); t.Span(receipt.InsurancePolicyNo); });
                    }
                    right.Item().Text(t => { t.Span("Insured Value: ").SemiBold(); t.Span($"INR {receipt.InsuredValue:N2}"); });
                });
            });

            // Lot Details Table
            col.Item().PaddingTop(14).Text("STORED COMMODITY & LOT DETAILS")
                .FontSize(9).Bold().FontColor(BrandGreen);

            col.Item().PaddingTop(5).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(22);   // #
                    columns.RelativeColumn(1.4f); // Lot Number
                    columns.RelativeColumn(1.1f); // Grain Name
                    columns.RelativeColumn(1.3f); // Godown / Stack
                    columns.RelativeColumn(1.5f); // Quality Info
                    columns.ConstantColumn(45);   // Bags
                    columns.ConstantColumn(70);   // Qty (Qtl)
                    columns.ConstantColumn(72);   // Value (INR)
                });

                table.Header(header =>
                {
                    void HeaderCell(string label, bool right = false)
                    {
                        var cell = header.Cell().Background(BrandGreen).PaddingVertical(6).PaddingHorizontal(5);
                        if (right) cell.AlignRight().Text(label).FontSize(8).Bold().FontColor(Colors.White);
                        else cell.Text(label).FontSize(8).Bold().FontColor(Colors.White);
                    }

                    HeaderCell("#");
                    HeaderCell("Lot Number");
                    HeaderCell("Grain Name");
                    HeaderCell("Godown & Stack");
                    HeaderCell("Quality Information");
                    HeaderCell("Bags", true);
                    HeaderCell("Qty (Qtl)", true);
                    HeaderCell("Value (INR)", true);
                });

                var idx = 1;
                foreach (var d in receipt.Details)
                {
                    var bg = idx % 2 == 0 ? "#F8FAFC" : "#FFFFFF";
                    var qualityLine = $"Grade: {d.GradeCode} | M: {d.MoisturePct:0.00}%" +
                        (d.ForeignMatterPct.HasValue ? $" | FM: {d.ForeignMatterPct:0.00}%" : "") +
                        (d.DamagedGrainPct.HasValue ? $" | Dmg: {d.DamagedGrainPct:0.00}%" : "");

                    table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(BorderGray).Padding(5).Text(idx.ToString()).FontSize(8.2f);
                    table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(BorderGray).Padding(5).Text(d.LotNo).FontSize(8.2f).SemiBold();
                    table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(BorderGray).Padding(5).Text(d.GrainName).FontSize(8.2f);
                    table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(BorderGray).Padding(5).Text(d.GodownAndStack ?? "Pending Allocation").FontSize(8);
                    table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(BorderGray).Padding(5).Text(qualityLine).FontSize(7.6f).FontColor(MutedText);
                    table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(BorderGray).Padding(5).AlignRight().Text(d.ReceiptBags.ToString("N0")).FontSize(8.2f);
                    table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(BorderGray).Padding(5).AlignRight().Text(d.QuantityQuintals.ToString("N3")).FontSize(8.2f).SemiBold();
                    table.Cell().Background(bg).BorderBottom(0.5f).BorderColor(BorderGray).Padding(5).AlignRight().Text(d.AssessedValue.ToString("N2")).FontSize(8.2f);
                    idx++;
                }

                // Totals row
                table.Cell().ColumnSpan(5).Background(BrandGreenLight).BorderTop(1).BorderColor(BrandGreen)
                    .Padding(6).AlignRight().Text($"TOTAL ({receipt.TotalLots} Lot(s)):").Bold().FontSize(8.5f).FontColor(BrandGreen);
                table.Cell().Background(BrandGreenLight).BorderTop(1).BorderColor(BrandGreen)
                    .Padding(6).AlignRight().Text(receipt.TotalBags.ToString("N0")).Bold().FontSize(8.5f).FontColor(BrandGreen);
                table.Cell().Background(BrandGreenLight).BorderTop(1).BorderColor(BrandGreen)
                    .Padding(6).AlignRight().Text(receipt.TotalQuantityQuintals.ToString("N3")).Bold().FontSize(8.5f).FontColor(BrandGreen);
                table.Cell().Background(BrandGreenLight).BorderTop(1).BorderColor(BrandGreen)
                    .Padding(6).AlignRight().Text(receipt.DeclaredValue.ToString("N2")).Bold().FontSize(8.5f).FontColor(BrandGreen);
            });

            if (!string.IsNullOrWhiteSpace(receipt.Remarks))
            {
                col.Item().PaddingTop(10).Border(0.5f).BorderColor(BorderGray).Padding(8)
                    .Text(t =>
                    {
                        t.Span("Remarks: ").SemiBold().FontSize(8.5f);
                        t.Span(receipt.Remarks).FontSize(8.5f).FontColor(MutedText);
                    });
            }

            // Standard terms & declarations
            col.Item().PaddingTop(14).Border(0.5f).BorderColor(BorderGray).Background("#F8FAFC").Padding(8).Column(terms =>
            {
                terms.Item().Text("TERMS & CONDITIONS").FontSize(7.5f).Bold().FontColor(MutedText);
                terms.Item().PaddingTop(2).Text("1. The above agricultural commodities are received subject to natural moisture shrinkage during storage.").FontSize(7.5f).FontColor(MutedText);
                terms.Item().Text("2. Grain release requires presentation of this receipt (or valid electronic authorization) and settlement of accrued storage charges.").FontSize(7.5f).FontColor(MutedText);
                terms.Item().Text("3. This warehouse receipt is reconciled against the corresponding physical Lot(s) and stack allocation records in GrainStock Pro.").FontSize(7.5f).FontColor(MutedText);
                if (!string.IsNullOrWhiteSpace(branding?.FooterNote))
                {
                    terms.Item().PaddingTop(2).Text($"4. {branding.FooterNote}").FontSize(7.5f).SemiBold().FontColor(DarkText);
                }
            });

            // Signatures + QR Verification block
            col.Item().PaddingTop(24).Row(row =>
            {
                row.RelativeItem().AlignBottom().Column(sig =>
                {
                    sig.Item().Height(36);
                    sig.Item().LineHorizontal(0.8f).LineColor(DarkText);
                    sig.Item().PaddingTop(4).Text("Depositor / Trader Signature").FontSize(8.5f).SemiBold();
                    sig.Item().Text(receipt.TraderName).FontSize(7.5f).FontColor(MutedText);
                });

                if (branding?.QrCodeBytes is { Length: > 0 } qrBytes)
                {
                    row.ConstantItem(12);
                    row.ConstantItem(152).AlignCenter().Column(qrCol =>
                    {
                        qrCol.Item().AlignCenter().Width(136).Height(136).Border(0.5f).BorderColor(BorderGray).Padding(4).Image(qrBytes);
                        qrCol.Item().PaddingTop(3).AlignCenter().Text("Scan to verify").FontSize(8).SemiBold().FontColor(BrandGreen);
                    });
                    row.ConstantItem(12);
                }
                else
                {
                    row.ConstantItem(60);
                }

                row.RelativeItem().AlignBottom().Column(sig =>
                {
                    if (branding?.SignatureBytes is { Length: > 0 } sigBytes)
                    {
                        sig.Item().Height(36).AlignCenter().Image(sigBytes).FitArea();
                    }
                    else
                    {
                        sig.Item().Height(36);
                    }
                    sig.Item().LineHorizontal(0.8f).LineColor(DarkText);
                    sig.Item().PaddingTop(4).Text("Authorized Signature").FontSize(8.5f).SemiBold();
                    sig.Item().Text($"Warehouse Manager — {receipt.WarehouseName}").FontSize(7.5f).FontColor(MutedText);
                });
            });
        });
    }

    private static void ComposeFooter(IContainer container, WarehouseReceiptDto receipt)
    {
        container.Column(col =>
        {
            col.Item().LineHorizontal(0.5f).LineColor(BorderGray);
            col.Item().PaddingTop(4).Row(row =>
            {
                var istNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330));
                row.RelativeItem().Text($"GrainStock Pro  |  {receipt.ReceiptNo}  |  Generated {istNow:dd MMM yyyy HH:mm} IST")
                    .FontSize(7.5f).FontColor(MutedText);
                row.ConstantItem(80).AlignRight().Text(x =>
                {
                    x.Span("Page ").FontSize(7.5f).FontColor(MutedText);
                    x.CurrentPageNumber().FontSize(7.5f).FontColor(MutedText);
                    x.Span(" of ").FontSize(7.5f).FontColor(MutedText);
                    x.TotalPages().FontSize(7.5f).FontColor(MutedText);
                });
            });
        });
    }
}
