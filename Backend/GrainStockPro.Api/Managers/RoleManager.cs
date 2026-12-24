using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

public sealed class RoleManager : IRoleManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _currentTenant;

    public RoleManager(IDbHelper dbHelper, ICurrentTenantService currentTenant)
    {
        _dbHelper = dbHelper;
        _currentTenant = currentTenant;
    }

    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        var orgId = _currentTenant.OrganizationId;

        const string sql = """
            SELECT
                r.role_id,
                r.organization_id,
                r.role_code,
                r.role_name,
                r.description,
                r.is_system_role,
                r.is_active,
                r.created_on,
                COUNT(u.user_id)::INT AS user_count
            FROM role_master r
            LEFT JOIN user_master u
                ON u.organization_id = r.organization_id
               AND u.role_id = r.role_id
               AND u.is_active = TRUE
            WHERE r.organization_id = @OrganizationId
            GROUP BY r.role_id
            ORDER BY r.is_system_role DESC, r.role_name ASC;
            """;

        return await _dbHelper.QueryAsync<RoleDto>(
            sql,
            new { OrganizationId = orgId },
            cancellationToken: cancellationToken);
    }

    public async Task<RoleDto> CreateRoleAsync(
        CreateRoleRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var orgId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        const string insertSql = """
            INSERT INTO role_master (
                organization_id, role_code, role_name, description, is_system_role, is_active, created_by
            )
            VALUES (
                @OrganizationId, @RoleCode, @RoleName, @Description, FALSE, TRUE, @CreatedBy
            )
            RETURNING role_id;
            """;

        var roleId = await _dbHelper.ExecuteScalarAsync<long>(
            insertSql,
            new
            {
                OrganizationId = orgId,
                RoleCode = request.RoleCode.Trim().ToUpperInvariant(),
                RoleName = request.RoleName.Trim(),
                Description = request.Description?.Trim(),
                CreatedBy = userId
            },
            cancellationToken: cancellationToken);

        return await GetRoleByIdAsync(orgId, roleId, cancellationToken);
    }

    public async Task<RoleDto> UpdateRoleAsync(
        long roleId,
        UpdateRoleRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var orgId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        var existing = await GetRoleByIdAsync(orgId, roleId, cancellationToken);
        if (existing.IsSystemRole && !request.IsActive)
        {
            throw new AppException("System roles cannot be deactivated.");
        }
        if (existing.IsSystemRole && !_currentTenant.IsSuperAdmin)
        {
            throw new ForbiddenException("Only a SUPER_ADMIN can modify system roles.");
        }

        const string sql = """
            UPDATE role_master
            SET role_name = @RoleName,
                description = @Description,
                is_active = @IsActive,
                modified_by = @ModifiedBy
            WHERE organization_id = @OrganizationId AND role_id = @RoleId;
            """;

        await _dbHelper.ExecuteAsync(
            sql,
            new
            {
                RoleName = request.RoleName.Trim(),
                Description = request.Description?.Trim(),
                request.IsActive,
                ModifiedBy = userId,
                OrganizationId = orgId,
                RoleId = roleId
            },
            cancellationToken: cancellationToken);

        return await GetRoleByIdAsync(orgId, roleId, cancellationToken);
    }

    public async Task<IReadOnlyList<RolePermissionDto>> GetRolePermissionsAsync(
        long roleId,
        CancellationToken cancellationToken = default)
    {
        var orgId = _currentTenant.OrganizationId;
        await GetRoleByIdAsync(orgId, roleId, cancellationToken);

        const string sql = """
            SELECT
                role_permission_id,
                role_id,
                module_code,
                module_name,
                can_view,
                can_create,
                can_edit,
                can_delete,
                can_approve,
                can_cancel,
                can_export
            FROM role_permission
            WHERE organization_id = @OrganizationId
              AND role_id = @RoleId
              AND is_active = TRUE
            ORDER BY module_code;
            """;

        return await _dbHelper.QueryAsync<RolePermissionDto>(
            sql,
            new { OrganizationId = orgId, RoleId = roleId },
            cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<RolePermissionDto>> SaveRolePermissionsAsync(
        long roleId,
        SaveRolePermissionsRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var orgId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        var role = await GetRoleByIdAsync(orgId, roleId, cancellationToken);
        if (role.IsSystemRole && !_currentTenant.IsSuperAdmin)
        {
            throw new ForbiddenException("Only a SUPER_ADMIN can modify permissions of system roles.");
        }

        await _dbHelper.ExecuteInTransactionAsync(async (_, transaction) =>
        {
            const string upsertSql = """
                INSERT INTO role_permission (
                    organization_id, role_id, module_code, module_name,
                    can_view, can_create, can_edit, can_delete, can_approve, can_cancel, can_export,
                    is_active, created_by
                )
                VALUES (
                    @OrganizationId, @RoleId, @ModuleCode, @ModuleName,
                    @CanView, @CanCreate, @CanEdit, @CanDelete, @CanApprove, @CanCancel, @CanExport,
                    TRUE, @UserId
                )
                ON CONFLICT (organization_id, role_id, module_code)
                DO UPDATE SET
                    module_name = EXCLUDED.module_name,
                    can_view    = EXCLUDED.can_view,
                    can_create  = EXCLUDED.can_create,
                    can_edit    = EXCLUDED.can_edit,
                    can_delete  = EXCLUDED.can_delete,
                    can_approve = EXCLUDED.can_approve,
                    can_cancel  = EXCLUDED.can_cancel,
                    can_export  = EXCLUDED.can_export,
                    is_active   = TRUE,
                    modified_by = @UserId;
                """;

            foreach (var item in request.Permissions)
            {
                await _dbHelper.ExecuteAsync(
                    upsertSql,
                    new
                    {
                        OrganizationId = orgId,
                        RoleId = roleId,
                        ModuleCode = item.ModuleCode.Trim().ToUpperInvariant(),
                        ModuleName = item.ModuleName.Trim(),
                        item.CanView,
                        item.CanCreate,
                        item.CanEdit,
                        item.CanDelete,
                        item.CanApprove,
                        item.CanCancel,
                        item.CanExport,
                        UserId = userId
                    },
                    transaction: transaction,
                    cancellationToken: cancellationToken);
            }

            return true;
        }, cancellationToken: cancellationToken);

        return await GetRolePermissionsAsync(roleId, cancellationToken);
    }

    private async Task<RoleDto> GetRoleByIdAsync(long orgId, long roleId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                r.role_id,
                r.organization_id,
                r.role_code,
                r.role_name,
                r.description,
                r.is_system_role,
                r.is_active,
                r.created_on,
                COUNT(u.user_id)::INT AS user_count
            FROM role_master r
            LEFT JOIN user_master u
                ON u.organization_id = r.organization_id
               AND u.role_id = r.role_id
               AND u.is_active = TRUE
            WHERE r.organization_id = @OrganizationId AND r.role_id = @RoleId
            GROUP BY r.role_id;
            """;

        return await _dbHelper.QueryFirstOrDefaultAsync<RoleDto>(
            sql,
            new { OrganizationId = orgId, RoleId = roleId },
            cancellationToken: cancellationToken)
            ?? throw new NotFoundException("Role not found in your organization.");
    }

    private void EnsureAdmin()
    {
        if (!_currentTenant.IsAdmin)
        {
            throw new ForbiddenException("Only organization administrators can manage roles and permissions.");
        }
    }
}
