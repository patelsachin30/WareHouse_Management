namespace GrainStockPro.Api.Common;

public interface ICurrentTenantService
{
    bool IsAuthenticated { get; }
    long UserId { get; }
    long OrganizationId { get; }
    string OrganizationCode { get; }
    string OrganizationName { get; }
    long RoleId { get; }
    string RoleCode { get; }
    string Email { get; }
    string FullName { get; }
    bool IsPlatformAdmin { get; }
    bool IsSuperAdmin { get; }
    bool IsAdmin { get; }
}
