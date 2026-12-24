using GrainStockPro.Api.DTOs;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GrainStockPro.Api.Reports;

/// <summary>
/// Generates a professional printable A4 Payment Receipt PDF using QuestPDF.
/// </summary>
public static class PaymentReceiptPdfGenerator
{
    private const string BrandGreen = "#14532D";
    private const string BorderGray = "#CBD5E1";
    private const string MutedText = "#475569";
    private const string DarkText = "#0F172A";

    public static byte[] Generate(PaymentDto payment, OrganizationBrandingAssets? branding = null)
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
                            info.Item().Text(payment.WarehouseName).FontSize(16).Bold().FontColor(BrandGreen);
                            info.Item().Text(payment.OrganizationName).FontSize(10).SemiBold();
                            if (!string.IsNullOrWhiteSpace(payment.WarehouseAddress))
                            {
                                info.Item().Text(payment.WarehouseAddress).FontSize(8.5f).FontColor(MutedText);
                            }
                        });
                        row.ConstantItem(180).AlignRight().Column(r =>
                        {
                            r.Item().AlignRight().Background("#DCFCE7").Border(1).BorderColor("#86EFAC")
                                .PaddingVertical(3).PaddingHorizontal(10)
                                .Text("PAYMENT RECEIPT").FontSize(9.5f).Bold().FontColor(BrandGreen);
                            r.Item().PaddingTop(4).AlignRight().Text(payment.PaymentNo).FontSize(11).Bold();
                            r.Item().AlignRight().Text($"Date: {payment.PaymentDate:dd MMM yyyy}").FontSize(8.5f).FontColor(MutedText);
                        });
                    });
                    col.Item().PaddingTop(6).LineHorizontal(1.5f).LineColor(BrandGreen);
                });

                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Item().Border(1).BorderColor(BorderGray).Background("#F8FAFC").Padding(14).Column(box =>
                    {
                        box.Item().Text(t => { t.Span("Received From: ").SemiBold(); t.Span(payment.TraderName).Bold(); });
                        if (!string.IsNullOrWhiteSpace(payment.TraderMobile))
                        {
                            box.Item().PaddingTop(4).Text(t => { t.Span("Mobile: ").SemiBold(); t.Span(payment.TraderMobile); });
                        }
                        box.Item().PaddingTop(4).Text(t => { t.Span("Payment Mode: ").SemiBold(); t.Span(payment.PaymentMode); });
                        if (!string.IsNullOrWhiteSpace(payment.ReferenceNo))
                        {
                            box.Item().PaddingTop(4).Text(t => { t.Span("Reference / UTR No: ").SemiBold(); t.Span(payment.ReferenceNo); });
                        }
                        if (!string.IsNullOrWhiteSpace(payment.BankName))
                        {
                            box.Item().PaddingTop(4).Text(t => { t.Span("Bank Name: ").SemiBold(); t.Span(payment.BankName); });
                        }
                        if (!string.IsNullOrWhiteSpace(payment.ChargeNo))
                        {
                            box.Item().PaddingTop(4).Text(t => { t.Span("Against Charge Bill: ").SemiBold(); t.Span(payment.ChargeNo); });
                        }
                        box.Item().PaddingTop(4).Text(t => { t.Span("Payment Type: ").SemiBold(); t.Span(payment.PaymentType); });
                        box.Item().PaddingTop(4).Text(t => { t.Span("Status: ").SemiBold(); t.Span(payment.PaymentStatus); });
                    });

                    col.Item().PaddingTop(14).Background("#F0FDF4").Border(1.5f).BorderColor(BrandGreen).Padding(14).Row(r =>
                    {
                        r.RelativeItem().Column(l =>
                        {
                            l.Item().Text("AMOUNT RECEIVED").FontSize(8.5f).Bold().FontColor(BrandGreen);
                            l.Item().Text($"Allocated: INR {payment.AllocatedAmount:N2}  |  Advance / Unallocated: INR {payment.UnallocatedAmount:N2}")
                                .FontSize(8.5f).FontColor(MutedText);
                        });
                        r.ConstantItem(170).AlignRight().AlignMiddle()
                            .Text($"INR {payment.PaymentAmount:N2}").FontSize(18).Bold().FontColor(BrandGreen);
                    });

                    if (!string.IsNullOrWhiteSpace(payment.Remarks))
                    {
                        col.Item().PaddingTop(12).Text(t => { t.Span("Remarks: ").SemiBold(); t.Span(payment.Remarks).FontColor(MutedText); });
                    }

                    col.Item().PaddingTop(36).Row(row =>
                    {
                        row.RelativeItem().AlignBottom().Column(s => { s.Item().Height(32); s.Item().LineHorizontal(0.8f).LineColor(DarkText); s.Item().PaddingTop(4).Text("Depositor Signature").FontSize(8.5f); });
                        row.ConstantItem(60);
                        row.RelativeItem().AlignBottom().Column(s =>
                        {
                            if (branding?.SignatureBytes is { Length: > 0 } sigBytes) s.Item().Height(32).AlignCenter().Image(sigBytes).FitArea();
                            else s.Item().Height(32);
                            s.Item().LineHorizontal(0.8f).LineColor(DarkText);
                            s.Item().PaddingTop(4).Text("Authorized Cashier / Accountant").FontSize(8.5f);
                        });
                    });
                });

                var istNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330));
                page.Footer().AlignCenter().Text($"GrainStock Pro  |  {payment.PaymentNo}  |  Generated {istNow:dd MMM yyyy HH:mm} IST").FontSize(8).FontColor(MutedText);
            });
        }).GeneratePdf();
    }
}
