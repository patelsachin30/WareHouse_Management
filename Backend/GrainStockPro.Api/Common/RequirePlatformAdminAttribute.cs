using GrainStockPro.Api.DBHelper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GrainStockPro.Api.Common;

/// <summary>
/// Restricts platform SaaS onboarding/management endpoints strictly to active PLATFORM_ADMIN users.
/// Client-organization SUPER_ADMIN users are always rejected with 403 Forbidden.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequirePlatformAdminAttribute : TypeFilterAttribute
{
    public RequirePlatformAdminAttribute()
        : base(typeof(PlatformAdminAuthorizationFilter))
    {
    }
}

public sealed class PlatformAdminAuthorizationFilter : IAsyncAuthorizationFilter
{
    private readonly ICurrentTenantService _tenant;
    private readonly IDbHelper _dbHelper;

    public PlatformAdminAuthorizationFilter(ICurrentTenantService tenant, IDbHelper dbHelper)
    {
        _tenant = tenant;
        _dbHelper = dbHelper;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (!_tenant.IsAuthenticated)
        {
            context.Result = new UnauthorizedObjectResult(ApiResponse<object>.Fail("Authentication is required."));
            return;
        }

        if (!_tenant.IsPlatformAdmin)
        {
            throw new ForbiddenException("Only PLATFORM_ADMIN can access organization onboarding and platform management.");
        }

        const string activeSql = """
            SELECT u.is_active AND o.is_active AND NOT u.is_locked AND UPPER(r.role_code) = 'PLATFORM_ADMIN'
            FROM user_master u
            INNER JOIN organization_master o ON o.organization_id = u.organization_id
            INNER JOIN role_master r ON r.organization_id = u.organization_id AND r.role_id = u.role_id
            WHERE u.organization_id = @OrgId AND u.user_id = @UserId
            LIMIT 1;
            """;

        var isValid = await _dbHelper.ExecuteScalarAsync<bool?>(
            activeSql,
            new { OrgId = _tenant.OrganizationId, UserId = _tenant.UserId },
            cancellationToken: context.HttpContext.RequestAborted);

        if (isValid != true)
        {
            context.Result = new UnauthorizedObjectResult(
                ApiResponse<object>.Fail("Your platform administrator account is inactive or locked."));
        }
    }
}
