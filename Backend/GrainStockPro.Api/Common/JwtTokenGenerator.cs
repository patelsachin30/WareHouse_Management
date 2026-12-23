using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using GrainStockPro.Api.DTOs;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace GrainStockPro.Api.Common;

public sealed class JwtTokenGenerator : IJwtTokenGenerator
{
    private readonly JwtSettings _jwtSettings;

    public JwtTokenGenerator(IOptions<JwtSettings> jwtOptions)
    {
        _jwtSettings = jwtOptions.Value;
    }

    public (string Token, DateTimeOffset ExpiresAtUtc) GenerateToken(AuthenticatedUserDto user)
    {
        if (string.IsNullOrWhiteSpace(_jwtSettings.SigningKey) || _jwtSettings.SigningKey.Length < 32)
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey must be configured with at least 32 characters.");
        }

        var now = DateTimeOffset.UtcNow;
        var expiryMinutes = _jwtSettings.AccessTokenExpirationMinutes > 0
            ? _jwtSettings.AccessTokenExpirationMinutes
            : 60;
        var expiresAt = now.AddMinutes(expiryMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.UserId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.RoleCode),
            new(ClaimTypesConstants.UserId, user.UserId.ToString()),
            new(ClaimTypesConstants.Username, user.Username),
            new(ClaimTypesConstants.FullName, user.FullName),
            new(ClaimTypesConstants.RoleId, user.RoleId.ToString()),
            new(ClaimTypesConstants.RoleCode, user.RoleCode),
            new(ClaimTypesConstants.OrganizationId, user.OrganizationId.ToString()),
            new(ClaimTypesConstants.OrganizationCode, user.OrganizationCode),
            new(ClaimTypesConstants.OrganizationName, user.OrganizationName)
        };

        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.SigningKey));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var tokenDescriptor = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        var encodedToken = new JwtSecurityTokenHandler().WriteToken(tokenDescriptor);
        return (encodedToken, expiresAt);
    }
}
