using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

public sealed class AuthManager : IAuthManager
{
    private const int MaxFailedLoginAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly IDbHelper _dbHelper;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;
    private readonly ICurrentTenantService _currentTenant;
    private readonly ILogger<AuthManager> _logger;

    public AuthManager(
        IDbHelper dbHelper,
        IPasswordHasher passwordHasher,
        IJwtTokenGenerator jwtTokenGenerator,
        ICurrentTenantService currentTenant,
        ILogger<AuthManager> logger)
    {
        _dbHelper = dbHelper;
        _passwordHasher = passwordHasher;
        _jwtTokenGenerator = jwtTokenGenerator;
        _currentTenant = currentTenant;
        _logger = logger;
    }

    public async Task<LoginResponseDto> LoginAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var orgCode = request.OrganizationCode.Trim().ToUpperInvariant();
        var identifier = request.EmailOrUsername.Trim();

        const string sql = """
            SELECT
                u.user_id,
                u.organization_id,
                o.organization_code,
                o.organization_name,
                o.is_active AS org_is_active,
                o.subscription_status,
                o.subscription_expires_on,
                u.role_id,
                r.role_code,
                r.role_name,
                u.username,
                u.email,
                u.mobile_no,
                u.full_name,
                u.password_hash,
                u.failed_login_attempts,
                u.is_locked,
                u.locked_until,
                u.is_active,
                u.last_login_on
            FROM user_master u
            INNER JOIN organization_master o ON o.organization_id = u.organization_id
            INNER JOIN role_master r ON r.organization_id = u.organization_id AND r.role_id = u.role_id
            WHERE UPPER(o.organization_code) = @OrgCode
              AND (LOWER(u.email) = LOWER(@Identifier) OR LOWER(u.username) = LOWER(@Identifier))
            LIMIT 1;
            """;

        var userRow = await _dbHelper.QueryFirstOrDefaultAsync<LoginUserRow>(
            sql,
            new { OrgCode = orgCode, Identifier = identifier },
            cancellationToken: cancellationToken);

        if (userRow is null)
        {
            throw new UnauthorizedException("Invalid organization code, email/username, or password.");
        }

        if (!userRow.OrgIsActive || !string.Equals(userRow.SubscriptionStatus, "ACTIVE", StringComparison.OrdinalIgnoreCase))
        {
            throw new ForbiddenException("Your organization subscription is not active. Please contact support.");
        }

        if (userRow.SubscriptionExpiresOn.HasValue)
        {
            var todayIst = DateOnly.FromDateTime(DateTime.UtcNow.AddMinutes(330));
            if (userRow.SubscriptionExpiresOn.Value < todayIst)
            {
                throw new ForbiddenException(
                    $"Your organization subscription expired on {userRow.SubscriptionExpiresOn.Value:dd MMM yyyy}. Please contact support to renew.");
            }
        }

        if (!userRow.IsActive)
        {
            throw new ForbiddenException("Your user account has been deactivated. Contact your administrator.");
        }

        if (userRow.IsLocked && userRow.LockedUntil.HasValue && userRow.LockedUntil.Value > DateTimeOffset.UtcNow)
        {
            throw new ForbiddenException(
                $"Account is temporarily locked due to repeated failed attempts. Try again after {userRow.LockedUntil.Value:HH:mm} UTC.");
        }

        if (!_passwordHasher.VerifyPassword(request.Password, userRow.PasswordHash))
        {
            await RecordFailedLoginAttemptAsync(userRow, cancellationToken);
            throw new UnauthorizedException("Invalid organization code, email/username, or password.");
        }

        const string resetSql = """
            UPDATE user_master
            SET failed_login_attempts = 0,
                is_locked = FALSE,
                locked_until = NULL,
                last_login_on = NOW()
            WHERE organization_id = @OrganizationId AND user_id = @UserId;
            """;

        await _dbHelper.ExecuteAsync(
            resetSql,
            new { userRow.OrganizationId, userRow.UserId },
            cancellationToken: cancellationToken);

        var permissions = await LoadPermissionsAsync(userRow.OrganizationId, userRow.RoleId, cancellationToken);

        var authUser = new AuthenticatedUserDto
        {
            UserId = userRow.UserId,
            OrganizationId = userRow.OrganizationId,
            OrganizationCode = userRow.OrganizationCode,
            OrganizationName = userRow.OrganizationName,
            RoleId = userRow.RoleId,
            RoleCode = userRow.RoleCode,
            RoleName = userRow.RoleName,
            Username = userRow.Username,
            Email = userRow.Email,
            FullName = userRow.FullName,
            MobileNo = userRow.MobileNo,
            LastLoginOn = DateTimeOffset.UtcNow,
            Permissions = permissions
        };

        var (token, expiresAtUtc) = _jwtTokenGenerator.GenerateToken(authUser);

        return new LoginResponseDto
        {
            AccessToken = token,
            TokenType = "Bearer",
            ExpiresAtUtc = expiresAtUtc,
            User = authUser
        };
    }

    public async Task<AuthenticatedUserDto> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var orgId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        const string sql = """
            SELECT
                u.user_id,
                u.organization_id,
                o.organization_code,
                o.organization_name,
                u.role_id,
                r.role_code,
                r.role_name,
                u.username,
                u.email,
                u.mobile_no,
                u.full_name,
                u.last_login_on
            FROM user_master u
            INNER JOIN organization_master o ON o.organization_id = u.organization_id
            INNER JOIN role_master r ON r.organization_id = u.organization_id AND r.role_id = u.role_id
            WHERE u.organization_id = @OrganizationId
              AND u.user_id = @UserId
              AND u.is_active = TRUE
            LIMIT 1;
            """;

        var user = await _dbHelper.QueryFirstOrDefaultAsync<AuthenticatedUserDto>(
            sql,
            new { OrganizationId = orgId, UserId = userId },
            cancellationToken: cancellationToken);

        if (user is null)
        {
            throw new UnauthorizedException("User session is no longer valid.");
        }

        var permissions = await LoadPermissionsAsync(orgId, user.RoleId, cancellationToken);

        return new AuthenticatedUserDto
        {
            UserId = user.UserId,
            OrganizationId = user.OrganizationId,
            OrganizationCode = user.OrganizationCode,
            OrganizationName = user.OrganizationName,
            RoleId = user.RoleId,
            RoleCode = user.RoleCode,
            RoleName = user.RoleName,
            Username = user.Username,
            Email = user.Email,
            FullName = user.FullName,
            MobileNo = user.MobileNo,
            LastLoginOn = user.LastLoginOn,
            Permissions = permissions
        };
    }

    public async Task ChangePasswordAsync(
        ChangePasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var orgId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
        {
            throw new AppException("New password must be different from the current password.");
        }

        const string fetchSql = """
            SELECT password_hash
            FROM user_master
            WHERE organization_id = @OrganizationId AND user_id = @UserId AND is_active = TRUE;
            """;

        var currentHash = await _dbHelper.QueryFirstOrDefaultAsync<string>(
            fetchSql,
            new { OrganizationId = orgId, UserId = userId },
            cancellationToken: cancellationToken);

        if (currentHash is null || !_passwordHasher.VerifyPassword(request.CurrentPassword, currentHash))
        {
            throw new AppException("Current password is incorrect.");
        }

        var newHash = _passwordHasher.HashPassword(request.NewPassword);

        const string updateSql = """
            UPDATE user_master
            SET password_hash = @PasswordHash,
                password_changed_on = NOW(),
                modified_by = @ModifiedBy
            WHERE organization_id = @OrganizationId AND user_id = @UserId;
            """;

        await _dbHelper.ExecuteAsync(
            updateSql,
            new { PasswordHash = newHash, ModifiedBy = userId, OrganizationId = orgId, UserId = userId },
            cancellationToken: cancellationToken);
    }

    public Task<ForgotPasswordResponseDto> ForgotPasswordAsync(
        ForgotPasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        // Log non-sensitive audit intent; never disclose whether the email exists.
        _logger.LogInformation(
            "Password reset requested for organization {OrganizationCode}.",
            request.OrganizationCode.Trim().ToUpperInvariant());

        return Task.FromResult(new ForgotPasswordResponseDto());
    }

    private async Task RecordFailedLoginAttemptAsync(LoginUserRow userRow, CancellationToken cancellationToken)
    {
        var lockUntil = DateTimeOffset.UtcNow.Add(LockoutDuration);

        const string sql = """
            UPDATE user_master
            SET failed_login_attempts = failed_login_attempts + 1,
                is_locked = CASE WHEN failed_login_attempts + 1 >= @MaxAttempts THEN TRUE ELSE is_locked END,
                locked_until = CASE WHEN failed_login_attempts + 1 >= @MaxAttempts THEN @LockedUntil ELSE locked_until END
            WHERE organization_id = @OrganizationId AND user_id = @UserId;
            """;

        await _dbHelper.ExecuteAsync(
            sql,
            new
            {
                MaxAttempts = MaxFailedLoginAttempts,
                LockedUntil = lockUntil,
                userRow.OrganizationId,
                userRow.UserId
            },
            cancellationToken: cancellationToken);
    }

    private async Task<IReadOnlyList<PermissionSummaryDto>> LoadPermissionsAsync(
        long organizationId,
        long roleId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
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

        return await _dbHelper.QueryAsync<PermissionSummaryDto>(
            sql,
            new { OrganizationId = organizationId, RoleId = roleId },
            cancellationToken: cancellationToken);
    }

    private sealed class LoginUserRow
    {
        public long UserId { get; init; }
        public long OrganizationId { get; init; }
        public string OrganizationCode { get; init; } = string.Empty;
        public string OrganizationName { get; init; } = string.Empty;
        public bool OrgIsActive { get; init; }
        public string SubscriptionStatus { get; init; } = string.Empty;
        public DateOnly? SubscriptionExpiresOn { get; init; }
        public long RoleId { get; init; }
        public string RoleCode { get; init; } = string.Empty;
        public string RoleName { get; init; } = string.Empty;
        public string Username { get; init; } = string.Empty;
        public string Email { get; init; } = string.Empty;
        public string MobileNo { get; init; } = string.Empty;
        public string FullName { get; init; } = string.Empty;
        public string PasswordHash { get; init; } = string.Empty;
        public int FailedLoginAttempts { get; init; }
        public bool IsLocked { get; init; }
        public DateTimeOffset? LockedUntil { get; init; }
        public bool IsActive { get; init; }
        public DateTimeOffset? LastLoginOn { get; init; }
    }
}
