using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

public sealed class UserManager : IUserManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _currentTenant;
    private readonly IPasswordHasher _passwordHasher;

    public UserManager(
        IDbHelper dbHelper,
        ICurrentTenantService currentTenant,
        IPasswordHasher passwordHasher)
    {
        _dbHelper = dbHelper;
        _currentTenant = currentTenant;
        _passwordHasher = passwordHasher;
    }

    public async Task<IReadOnlyList<UserListItemDto>> GetUsersAsync(
        string? search,
        CancellationToken cancellationToken = default)
    {
        var orgId = _currentTenant.OrganizationId;
        var pattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";

        const string sql = """
            SELECT
                u.user_id,
                u.organization_id,
                u.role_id,
                r.role_code,
                r.role_name,
                u.username,
                u.email,
                u.mobile_no,
                u.full_name,
                u.is_locked,
                u.is_active,
                u.last_login_on,
                u.created_on
            FROM user_master u
            INNER JOIN role_master r ON r.organization_id = u.organization_id AND r.role_id = u.role_id
            WHERE u.organization_id = @OrganizationId
              AND (@Pattern::TEXT IS NULL OR
                   u.full_name ILIKE @Pattern OR
                   u.email ILIKE @Pattern OR
                   u.username ILIKE @Pattern)
            ORDER BY u.created_on DESC;
            """;

        return await _dbHelper.QueryAsync<UserListItemDto>(
            sql,
            new { OrganizationId = orgId, Pattern = pattern },
            cancellationToken: cancellationToken);
    }

    public async Task<PagedResult<UserListItemDto>> GetPagedUsersAsync(
        string? search, bool? isActive, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var orgId = _currentTenant.OrganizationId;
        var pattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";

        const string countSql = """
            SELECT COUNT(*)::INT
            FROM user_master u
            WHERE u.organization_id = @OrganizationId
              AND (@IsActive::BOOLEAN IS NULL OR u.is_active = @IsActive)
              AND (@Pattern::TEXT IS NULL OR
                   u.full_name ILIKE @Pattern OR
                   u.email ILIKE @Pattern OR
                   u.username ILIKE @Pattern);
            """;

        const string listSql = """
            SELECT
                u.user_id, u.organization_id, u.role_id, r.role_code, r.role_name,
                u.username, u.email, u.mobile_no, u.full_name,
                u.is_locked, u.is_active, u.last_login_on, u.created_on
            FROM user_master u
            INNER JOIN role_master r ON r.organization_id = u.organization_id AND r.role_id = u.role_id
            WHERE u.organization_id = @OrganizationId
              AND (@IsActive::BOOLEAN IS NULL OR u.is_active = @IsActive)
              AND (@Pattern::TEXT IS NULL OR
                   u.full_name ILIKE @Pattern OR
                   u.email ILIKE @Pattern OR
                   u.username ILIKE @Pattern)
            ORDER BY u.created_on DESC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new { OrganizationId = orgId, IsActive = isActive, Pattern = pattern, PageSize = pageSize, Offset = offset };
        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: cancellationToken);
        var items = await _dbHelper.QueryAsync<UserListItemDto>(listSql, param, cancellationToken: cancellationToken);
        return PagedResult<UserListItemDto>.Create(items, total, page, pageSize);
    }

    public Task<IReadOnlyList<LookupItemDto>> GetLookupAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT user_id AS id, username AS code, full_name AS name
            FROM user_master
            WHERE organization_id = @OrganizationId AND is_active = TRUE
            ORDER BY full_name;
            """;
        return _dbHelper.QueryAsync<LookupItemDto>(sql, new { OrganizationId = _currentTenant.OrganizationId }, cancellationToken: cancellationToken);
    }

    public async Task<UserListItemDto> GetUserByIdAsync(long userId, CancellationToken cancellationToken = default)
    {
        var orgId = _currentTenant.OrganizationId;

        const string sql = """
            SELECT
                u.user_id,
                u.organization_id,
                u.role_id,
                r.role_code,
                r.role_name,
                u.username,
                u.email,
                u.mobile_no,
                u.full_name,
                u.is_locked,
                u.is_active,
                u.last_login_on,
                u.created_on
            FROM user_master u
            INNER JOIN role_master r ON r.organization_id = u.organization_id AND r.role_id = u.role_id
            WHERE u.organization_id = @OrganizationId AND u.user_id = @UserId;
            """;

        return await _dbHelper.QueryFirstOrDefaultAsync<UserListItemDto>(
            sql,
            new { OrganizationId = orgId, UserId = userId },
            cancellationToken: cancellationToken)
            ?? throw new NotFoundException("User not found in your organization.");
    }

    public async Task<UserListItemDto> CreateUserAsync(
        CreateUserRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var orgId = _currentTenant.OrganizationId;
        var currentUserId = _currentTenant.UserId;

        await EnsureRoleExistsAsync(orgId, request.RoleId, cancellationToken);

        var passwordHash = _passwordHasher.HashPassword(request.Password);

        const string insertSql = """
            INSERT INTO user_master (
                organization_id, role_id, username, email, mobile_no,
                full_name, password_hash, password_changed_on, is_active, created_by
            )
            VALUES (
                @OrganizationId, @RoleId, @Username, @Email, @MobileNo,
                @FullName, @PasswordHash, NOW(), TRUE, @CreatedBy
            )
            RETURNING user_id;
            """;

        var newUserId = await _dbHelper.ExecuteScalarAsync<long>(
            insertSql,
            new
            {
                OrganizationId = orgId,
                request.RoleId,
                Username = request.Username.Trim().ToLowerInvariant(),
                Email = request.Email.Trim().ToLowerInvariant(),
                MobileNo = request.MobileNo.Trim(),
                FullName = request.FullName.Trim(),
                PasswordHash = passwordHash,
                CreatedBy = currentUserId
            },
            cancellationToken: cancellationToken);

        return await GetUserByIdAsync(newUserId, cancellationToken);
    }

    public async Task<UserListItemDto> UpdateUserAsync(
        long userId,
        UpdateUserRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var orgId = _currentTenant.OrganizationId;
        var currentUserId = _currentTenant.UserId;

        await EnsureCanManageTargetUserAsync(orgId, userId, cancellationToken);
        await EnsureRoleExistsAsync(orgId, request.RoleId, cancellationToken);

        const string sql = """
            UPDATE user_master
            SET role_id = @RoleId,
                email = @Email,
                mobile_no = @MobileNo,
                full_name = @FullName,
                modified_by = @ModifiedBy
            WHERE organization_id = @OrganizationId AND user_id = @UserId;
            """;

        var affected = await _dbHelper.ExecuteAsync(
            sql,
            new
            {
                request.RoleId,
                Email = request.Email.Trim().ToLowerInvariant(),
                MobileNo = request.MobileNo.Trim(),
                FullName = request.FullName.Trim(),
                ModifiedBy = currentUserId,
                OrganizationId = orgId,
                UserId = userId
            },
            cancellationToken: cancellationToken);

        if (affected == 0)
        {
            throw new NotFoundException("User not found in your organization.");
        }

        return await GetUserByIdAsync(userId, cancellationToken);
    }

    public async Task<UserListItemDto> UpdateUserStatusAsync(
        long userId,
        UpdateUserStatusRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var orgId = _currentTenant.OrganizationId;
        var currentUserId = _currentTenant.UserId;

        if (userId == currentUserId && !request.IsActive)
        {
            throw new AppException("You cannot deactivate your own account.");
        }

        await EnsureCanManageTargetUserAsync(orgId, userId, cancellationToken);

        const string sql = """
            UPDATE user_master
            SET is_active = @IsActive,
                is_locked = CASE WHEN @UnlockAccount THEN FALSE ELSE is_locked END,
                locked_until = CASE WHEN @UnlockAccount THEN NULL ELSE locked_until END,
                failed_login_attempts = CASE WHEN @UnlockAccount THEN 0 ELSE failed_login_attempts END,
                modified_by = @ModifiedBy
            WHERE organization_id = @OrganizationId AND user_id = @UserId;
            """;

        var affected = await _dbHelper.ExecuteAsync(
            sql,
            new
            {
                request.IsActive,
                request.UnlockAccount,
                ModifiedBy = currentUserId,
                OrganizationId = orgId,
                UserId = userId
            },
            cancellationToken: cancellationToken);

        if (affected == 0)
        {
            throw new NotFoundException("User not found in your organization.");
        }

        return await GetUserByIdAsync(userId, cancellationToken);
    }

    public async Task ResetPasswordAsync(
        long userId,
        ResetUserPasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var orgId = _currentTenant.OrganizationId;
        var currentUserId = _currentTenant.UserId;

        await EnsureCanManageTargetUserAsync(orgId, userId, cancellationToken);
        var hash = _passwordHasher.HashPassword(request.NewPassword);

        const string sql = """
            UPDATE user_master
            SET password_hash = @PasswordHash,
                password_changed_on = NOW(),
                is_locked = FALSE,
                locked_until = NULL,
                failed_login_attempts = 0,
                modified_by = @ModifiedBy
            WHERE organization_id = @OrganizationId AND user_id = @UserId;
            """;

        var affected = await _dbHelper.ExecuteAsync(
            sql,
            new { PasswordHash = hash, ModifiedBy = currentUserId, OrganizationId = orgId, UserId = userId },
            cancellationToken: cancellationToken);

        if (affected == 0)
        {
            throw new NotFoundException("User not found in your organization.");
        }
    }

    private void EnsureAdmin()
    {
        if (!_currentTenant.IsAdmin)
        {
            throw new ForbiddenException("Only organization administrators can manage users.");
        }
    }

    private async Task EnsureCanManageTargetUserAsync(long orgId, long targetUserId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT r.role_code
            FROM user_master u
            JOIN role_master r ON r.organization_id = u.organization_id AND r.role_id = u.role_id
            WHERE u.organization_id = @OrganizationId AND u.user_id = @UserId
            LIMIT 1;
            """;

        var targetRoleCode = await _dbHelper.ExecuteScalarAsync<string?>(
            sql,
            new { OrganizationId = orgId, UserId = targetUserId },
            cancellationToken: cancellationToken);

        if (targetRoleCode is null)
        {
            throw new NotFoundException("User not found in your organization.");
        }

        if (string.Equals(targetRoleCode, "SUPER_ADMIN", StringComparison.OrdinalIgnoreCase) && !_currentTenant.IsSuperAdmin)
        {
            throw new ForbiddenException("Only a SUPER_ADMIN can modify or reset another SUPER_ADMIN account.");
        }
    }

    private async Task EnsureRoleExistsAsync(long orgId, long roleId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT role_code
            FROM role_master
            WHERE organization_id = @OrganizationId AND role_id = @RoleId AND is_active = TRUE
            LIMIT 1;
            """;

        var roleCode = await _dbHelper.ExecuteScalarAsync<string?>(
            sql,
            new { OrganizationId = orgId, RoleId = roleId },
            cancellationToken: cancellationToken);

        if (roleCode is null)
        {
            throw new AppException("Selected role does not exist or is inactive in your organization.");
        }

        if (string.Equals(roleCode, "SUPER_ADMIN", StringComparison.OrdinalIgnoreCase) && !_currentTenant.IsSuperAdmin)
        {
            throw new ForbiddenException("Only a SUPER_ADMIN can assign the SUPER_ADMIN role.");
        }
    }
}
