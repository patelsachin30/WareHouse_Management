using System.Text.RegularExpressions;

namespace GrainStockPro.Api.Common;

/// <summary>
/// Validates and decodes safe base64 PNG/JPEG data URLs for organization logo &amp; signature branding.
/// Rejects SVG/HTML/oversized payloads to prevent XSS and database bloat.
/// </summary>
public static partial class ImageDataUrlHelper
{
    public const int MaxImageBytes = 512 * 1024; // 512 KB

    public static string? NormalizeAndValidate(string? dataUrl, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(dataUrl))
        {
            return null;
        }

        var trimmed = dataUrl.Trim();
        var match = AllowedDataUrlRegex().Match(trimmed);
        if (!match.Success)
        {
            throw new AppException($"{fieldName} must be a valid PNG or JPEG image (data URL). SVG and other formats are not allowed.");
        }

        var base64 = match.Groups[2].Value;
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(base64);
        }
        catch (FormatException)
        {
            throw new AppException($"{fieldName} contains invalid base64 image data.");
        }

        if (bytes.Length == 0)
        {
            throw new AppException($"{fieldName} image is empty.");
        }
        if (bytes.Length > MaxImageBytes)
        {
            throw new AppException($"{fieldName} must be 512 KB or smaller.");
        }

        var mime = match.Groups[1].Value.ToLowerInvariant();
        if (mime == "image/jpg") mime = "image/jpeg";

        // Basic magic-byte check
        var isPng = bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47;
        var isJpeg = bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
        if ((mime == "image/png" && !isPng) || (mime == "image/jpeg" && !isJpeg))
        {
            throw new AppException($"{fieldName} content does not match the declared PNG/JPEG format.");
        }

        return $"data:{mime};base64,{base64}";
    }

    public static byte[]? TryDecodeBytes(string? dataUrl)
    {
        if (string.IsNullOrWhiteSpace(dataUrl))
        {
            return null;
        }

        var match = AllowedDataUrlRegex().Match(dataUrl.Trim());
        if (!match.Success)
        {
            return null;
        }

        try
        {
            var bytes = Convert.FromBase64String(match.Groups[2].Value);
            return bytes.Length > 0 && bytes.Length <= MaxImageBytes ? bytes : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    [GeneratedRegex("^data:(image/(?:png|jpeg|jpg));base64,([A-Za-z0-9+/=\\s]+)$", RegexOptions.IgnoreCase)]
    private static partial Regex AllowedDataUrlRegex();
}
