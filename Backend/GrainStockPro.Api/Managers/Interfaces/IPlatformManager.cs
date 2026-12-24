using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Managers.Interfaces;

public interface IPlatformManager
{
    Task<PlatformSummaryDto> GetSummaryAsync(CancellationToken ct = default);
    Task<PagedResult<PlatformOrganizationDto>> GetOrganizationsAsync(
        string? search, string? subscriptionStatus, string? subscriptionPlan,
        int page, int pageSize, CancellationToken ct = default);
    Task<string> GetNextOrganizationCodeAsync(CancellationToken ct = default);
    Task<PlatformOrganizationDto> GetOrganizationByIdAsync(long orgId, CancellationToken ct = default);
    Task<PlatformOrganizationDto> OnboardOrganizationAsync(OnboardOrganizationRequestDto request, CancellationToken ct = default);
    Task<PlatformOrganizationDto> UpdateOrganizationAsync(long orgId, UpdateOrganizationPlanRequestDto request, CancellationToken ct = default);
    Task<PlatformOrganizationDto> RenewOrganizationAsync(long orgId, CancellationToken ct = default);
    Task ResetPrimaryAdminPasswordAsync(long orgId, string newPassword, CancellationToken ct = default);

    Task<IReadOnlyList<SubscriptionPlanDto>> GetPlansAsync(CancellationToken ct = default);
    Task<SubscriptionPlanDto> CreatePlanAsync(SaveSubscriptionPlanRequestDto request, CancellationToken ct = default);
    Task<SubscriptionPlanDto> UpdatePlanAsync(long planId, SaveSubscriptionPlanRequestDto request, CancellationToken ct = default);

    Task<PagedResult<PlatformAuditLogDto>> GetAuditLogsAsync(
        string? actionType, string? search, int page, int pageSize, CancellationToken ct = default);

    Task<IReadOnlyList<PlatformWarehouseStockDto>> GetWarehouseStockAsync(
        long? organizationId, string? search, CancellationToken ct = default);
}
