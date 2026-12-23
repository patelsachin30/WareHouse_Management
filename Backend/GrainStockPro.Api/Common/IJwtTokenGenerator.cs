using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Common;

public interface IJwtTokenGenerator
{
    (string Token, DateTimeOffset ExpiresAtUtc) GenerateToken(AuthenticatedUserDto user);
}
