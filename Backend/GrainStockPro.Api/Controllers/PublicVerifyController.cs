using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GrainStockPro.Api.Controllers;

/// <summary>
/// Public read-only QR verification endpoints for Warehouse Receipts and Gate Passes.
/// Exposes only non-sensitive authenticity &amp; status details (no mobile, bank, GST, or monetary values).
/// </summary>
[ApiController]
[Route("api/verify")]
[AllowAnonymous]
public sealed class PublicVerifyController : ControllerBase
{
    private readonly IDbHelper _dbHelper;

    public PublicVerifyController(IDbHelper dbHelper)
    {
        _dbHelper = dbHelper;
    }

    [HttpGet("receipt/{token:guid}")]
    public async Task<ActionResult<ApiResponse<PublicReceiptVerifyDto>>> VerifyReceipt(
        Guid token, CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                TRUE AS found,
                r.receipt_no,
                r.receipt_date,
                r.receipt_type,
                CASE
                    WHEN r.is_cancelled THEN 'CANCELLED'
                    WHEN r.pledge_status = 'PLEDGED' THEN 'PLEDGED'
                    ELSE r.receipt_status
                END AS status,
                o.organization_name,
                w.warehouse_name,
                t.business_name AS trader_name,
                (SELECT STRING_AGG(DISTINCT g.grain_name, ', ' ORDER BY g.grain_name)
                 FROM receipt_detail rd
                 JOIN grain_master g ON g.organization_id = rd.organization_id AND g.grain_id = rd.grain_id
                 WHERE rd.organization_id = r.organization_id AND rd.receipt_id = r.receipt_id) AS grain_summary,
                r.total_bags,
                r.total_weight AS total_quantity,
                u.unit_code,
                r.is_cancelled,
                r.cancellation_reason,
                NOW() AS verified_at_utc
            FROM warehouse_receipt r
            INNER JOIN organization_master o ON o.organization_id = r.organization_id
            INNER JOIN warehouse_master w ON w.organization_id = r.organization_id AND w.warehouse_id = r.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = r.organization_id AND t.trader_id = r.trader_id
            INNER JOIN unit_master u ON u.organization_id = r.organization_id AND u.unit_id = r.unit_id
            WHERE r.verification_token = @Token
            LIMIT 1;
            """;

        var result = await _dbHelper.QueryFirstOrDefaultAsync<PublicReceiptVerifyDto>(
            sql, new { Token = token }, cancellationToken: ct);

        if (result is null)
        {
            return NotFound(ApiResponse<PublicReceiptVerifyDto>.Fail("Invalid or unknown warehouse receipt verification QR code."));
        }

        return Ok(ApiResponse<PublicReceiptVerifyDto>.Ok(result, "Warehouse receipt verified."));
    }

    [HttpGet("gatepass/{token:guid}")]
    public async Task<ActionResult<ApiResponse<PublicGatePassVerifyDto>>> VerifyGatePass(
        Guid token, CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                TRUE AS found,
                gp.gate_pass_no,
                COALESCE(ot.outward_no, '') AS outward_no,
                CASE WHEN gp.is_cancelled OR COALESCE(ot.is_cancelled, FALSE) THEN 'CANCELLED' ELSE gp.gate_pass_status END AS status,
                o.organization_name,
                w.warehouse_name,
                gp.vehicle_no,
                gp.total_bags,
                gp.total_weight,
                u.unit_code,
                gp.issued_on,
                (gp.is_cancelled OR COALESCE(ot.is_cancelled, FALSE)) AS is_cancelled,
                NOW() AS verified_at_utc
            FROM gate_pass gp
            LEFT JOIN outward_transaction ot ON ot.organization_id = gp.organization_id AND ot.outward_id = gp.outward_id
            INNER JOIN organization_master o ON o.organization_id = gp.organization_id
            INNER JOIN warehouse_master w ON w.organization_id = gp.organization_id AND w.warehouse_id = gp.warehouse_id
            INNER JOIN unit_master u ON u.organization_id = gp.organization_id AND u.unit_id = gp.unit_id
            WHERE gp.verification_token = @Token
            LIMIT 1;
            """;

        var result = await _dbHelper.QueryFirstOrDefaultAsync<PublicGatePassVerifyDto>(
            sql, new { Token = token }, cancellationToken: ct);

        if (result is null)
        {
            return NotFound(ApiResponse<PublicGatePassVerifyDto>.Fail("Invalid or unknown gate pass verification QR code."));
        }

        return Ok(ApiResponse<PublicGatePassVerifyDto>.Ok(result, "Gate pass verified."));
    }
}
