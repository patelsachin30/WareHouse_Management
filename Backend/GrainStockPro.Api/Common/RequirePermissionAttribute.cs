using GrainStockPro.Api.DBHelper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GrainStockPro.Api.Common;

public enum PermissionAction
{
    View,
    Create,
    Edit,
    Delete,
    Approve,
    Cancel,
    Export
}

/// <summary>
/// Enforces tenant-scoped Role_Permission checks and active user/organization status on API actions.
/// SUPER_ADMIN bypasses module flags inside its own organization only.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute : TypeFilterAttribute
{
    public RequirePermissionAttribute(string moduleCode, PermissionAction action)
        : base(typeof(PermissionAuthorizationFilter))
    {
        Arguments = [moduleCode, action];
    }
}

public sealed class PermissionAuthorizationFilter : IAsyncAuthorizationFilter
{
    private readonly string _moduleCode;
    private readonly PermissionAction _action;
    private readonly ICurrentTenantService _tenant;
    private readonly IDbHelper _dbHelper;

    public PermissionAuthorizationFilter(
        string moduleCode,
        PermissionAction action,
        ICurrentTenantService tenant,
        IDbHelper dbHelper)
    {
        _moduleCode = moduleCode.Trim().ToUpperInvariant();
        _action = action;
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

        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;
        var roleId = _tenant.RoleId;

        // Verify user & organization remain active (immediate revocation on deactivation)
        const string activeSql = """
            SELECT u.is_active AND o.is_active AND NOT u.is_locked AS is_valid
            FROM user_master u
            JOIN organization_master o ON o.organization_id = u.organization_id
            WHERE u.organization_id = @OrgId AND u.user_id = @UserId
            LIMIT 1;
            """;

        var isValid = await _dbHelper.ExecuteScalarAsync<bool?>(
            activeSql,
            new { OrgId = orgId, UserId = userId },
            cancellationToken: context.HttpContext.RequestAborted);

        if (isValid != true)
        {
            context.Result = new UnauthorizedObjectResult(
                ApiResponse<object>.Fail("Your account or organization is inactive or locked. Please sign in again."));
            return;
        }

        // SUPER_ADMIN always has full permissions within its own organization (never cross-tenant)
        if (_tenant.IsSuperAdmin)
        {
            return;
        }

        var columnName = _action switch
        {
            PermissionAction.View => "can_view",
            PermissionAction.Create => "can_create",
            PermissionAction.Edit => "can_edit",
            PermissionAction.Delete => "can_delete",
            PermissionAction.Approve => "can_approve",
            PermissionAction.Cancel => "can_cancel",
            PermissionAction.Export => "can_export",
            _ => throw new ArgumentOutOfRangeException()
        };

        var permSql = $"""
            SELECT {columnName}
            FROM role_permission
            WHERE organization_id = @OrgId
              AND role_id = @RoleId
              AND UPPER(module_code) = @ModuleCode
              AND is_active = TRUE
            LIMIT 1;
            """;

        var allowed = await _dbHelper.ExecuteScalarAsync<bool?>(
            permSql,
            new { OrgId = orgId, RoleId = roleId, ModuleCode = _moduleCode },
            cancellationToken: context.HttpContext.RequestAborted);

        if (allowed != true)
        {
            throw new ForbiddenException($"You do not have '{_action}' permission on module '{_moduleCode}'.");
        }
    }
}
