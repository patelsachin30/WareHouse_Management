using System.Security.Claims;

namespace GrainStockPro.Api.Common;

/// <summary>
/// Resolves the authenticated user and tenant Organization_Id from the current JWT principal.
/// Ensures strict Organization_Id isolation across all Manager database queries.
/// </summary>
public sealed class CurrentTenantService : ICurrentTenantService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentTenantService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;

    public long UserId => GetRequiredLongClaim(ClaimTypesConstants.UserId);

    public long OrganizationId => GetRequiredLongClaim(ClaimTypesConstants.OrganizationId);

    public string OrganizationCode => GetClaim(ClaimTypesConstants.OrganizationCode);

    public string OrganizationName => GetClaim(ClaimTypesConstants.OrganizationName);

    public long RoleId => GetRequiredLongClaim(ClaimTypesConstants.RoleId);

    public string RoleCode => GetClaim(ClaimTypesConstants.RoleCode);

    public string Email => User?.FindFirstValue(ClaimTypes.Email) ?? string.Empty;

    public string FullName => GetClaim(ClaimTypesConstants.FullName);

    public bool IsPlatformAdmin =>
        string.Equals(RoleCode, "PLATFORM_ADMIN", StringComparison.OrdinalIgnoreCase);

    public bool IsSuperAdmin =>
        string.Equals(RoleCode, "SUPER_ADMIN", StringComparison.OrdinalIgnoreCase);

    public bool IsAdmin =>
        IsSuperAdmin ||
        string.Equals(RoleCode, "WAREHOUSE_ADMIN", StringComparison.OrdinalIgnoreCase);

    private string GetClaim(string claimType) => User?.FindFirstValue(claimType) ?? string.Empty;

    private long GetRequiredLongClaim(string claimType)
    {
        var raw = User?.FindFirstValue(claimType);
        if (long.TryParse(raw, out var value) && value > 0)
        {
            return value;
        }

        throw new UnauthorizedException($"Missing or invalid '{claimType}' claim in token.");
    }
}
