using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Reports;

namespace GrainStockPro.Api.Managers;

/// <summary>
/// Loads organization logo/signature/footer branding from DB and optionally builds a QR code PNG
/// for public document verification.
/// </summary>
public static class OrganizationBrandingLoader
{
    public static async Task<OrganizationBrandingAssets> LoadForPdfAsync(
        IDbHelper dbHelper,
        long orgId,
        string? verificationUrl,
        CancellationToken ct)
    {
        const string sql = """
            SELECT logo_data_url, signature_data_url, receipt_footer_note
            FROM organization_master
            WHERE organization_id = @OrgId;
            """;

        var row = await dbHelper.QueryFirstOrDefaultAsync<BrandingRow>(
            sql, new { OrgId = orgId }, cancellationToken: ct);

        byte[]? qrBytes = null;
        if (!string.IsNullOrWhiteSpace(verificationUrl))
        {
            qrBytes = QrCodeHelper.GeneratePng(verificationUrl, pixelsPerModule: 10);
        }

        return new OrganizationBrandingAssets
        {
            LogoBytes = ImageDataUrlHelper.TryDecodeBytes(row?.LogoDataUrl),
            SignatureBytes = ImageDataUrlHelper.TryDecodeBytes(row?.SignatureDataUrl),
            FooterNote = row?.ReceiptFooterNote,
            QrCodeBytes = qrBytes,
            VerificationUrl = verificationUrl
        };
    }

    public static string ResolvePublicBaseUrl(IConfiguration configuration, IHttpContextAccessor? httpContextAccessor)
    {
        var configured = configuration["App:PublicBaseUrl"]?.Trim().TrimEnd('/');
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        var origin = httpContextAccessor?.HttpContext?.Request.Headers.Origin.FirstOrDefault()?.Trim().TrimEnd('/');
        if (!string.IsNullOrWhiteSpace(origin))
        {
            return origin;
        }

        return configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()?.FirstOrDefault()?.Trim().TrimEnd('/')
            ?? "http://localhost:4200";
    }

    private sealed class BrandingRow
    {
        public string? LogoDataUrl { get; init; }
        public string? SignatureDataUrl { get; init; }
        public string? ReceiptFooterNote { get; init; }
    }
}
