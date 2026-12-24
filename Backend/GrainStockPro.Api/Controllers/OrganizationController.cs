using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

/// <summary>
/// Manages per-organization branding (logo, authorized signature, receipt footer note).
/// Strictly scoped to the authenticated user's Organization_Id.
/// </summary>
[ApiController]
[Route("api/organization")]
[Authorize]
public sealed class OrganizationController : ControllerBase
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;

    public OrganizationController(IDbHelper dbHelper, ICurrentTenantService tenant)
    {
        _dbHelper = dbHelper;
        _tenant = tenant;
    }

    [HttpGet("branding")]
    public async Task<ActionResult<ApiResponse<OrganizationBrandingDto>>> GetBranding(CancellationToken ct = default)
    {
        const string sql = """
            SELECT organization_id, organization_code, organization_name,
                   logo_data_url, signature_data_url, receipt_footer_note
            FROM organization_master
            WHERE organization_id = @OrgId;
            """;

        var branding = await _dbHelper.QueryFirstOrDefaultAsync<OrganizationBrandingDto>(
            sql, new { OrgId = _tenant.OrganizationId }, cancellationToken: ct)
            ?? throw new NotFoundException("Organization not found.");

        return Ok(ApiResponse<OrganizationBrandingDto>.Ok(branding));
    }

    [HttpPut("branding")]
    [RequirePermission("MASTERS", PermissionAction.Edit)]
    public async Task<ActionResult<ApiResponse<OrganizationBrandingDto>>> UpdateBranding(
        [FromBody] UpdateOrganizationBrandingRequestDto request, CancellationToken ct = default)
    {
        var logo = ImageDataUrlHelper.NormalizeAndValidate(request.LogoDataUrl, "Logo");
        var signature = ImageDataUrlHelper.NormalizeAndValidate(request.SignatureDataUrl, "Signature");
        var footerNote = string.IsNullOrWhiteSpace(request.ReceiptFooterNote) ? null : request.ReceiptFooterNote.Trim();

        const string updateSql = """
            UPDATE organization_master
            SET logo_data_url = @Logo,
                signature_data_url = @Signature,
                receipt_footer_note = @FooterNote,
                modified_by = @UserId
            WHERE organization_id = @OrgId;
            """;

        await _dbHelper.ExecuteAsync(
            updateSql,
            new
            {
                Logo = logo,
                Signature = signature,
                FooterNote = footerNote,
                UserId = _tenant.UserId,
                OrgId = _tenant.OrganizationId
            },
            cancellationToken: ct);

        await _dbHelper.ExecuteAsync("""
            INSERT INTO platform_audit_log (
                action_type, target_type, target_id, target_code, details, performed_by_user_id, performed_by_email
            )
            VALUES (
                'BRANDING_UPDATED', 'BRANDING', @OrgId, @OrgCode, @Details, @UserId, @Email
            );
            """,
            new
            {
                OrgId = _tenant.OrganizationId,
                OrgCode = _tenant.OrganizationCode,
                Details = $"Updated branding (Logo: {(logo is null ? "Removed/None" : "Set")}, Signature: {(signature is null ? "Removed/None" : "Set")}).",
                UserId = _tenant.UserId,
                Email = _tenant.Email
            },
            cancellationToken: ct);

        return await GetBranding(ct);
    }
}
