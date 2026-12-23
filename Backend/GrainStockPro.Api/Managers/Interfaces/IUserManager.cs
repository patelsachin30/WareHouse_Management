using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Managers.Interfaces;

public interface IUserManager
{
    Task<IReadOnlyList<UserListItemDto>> GetUsersAsync(string? search, CancellationToken cancellationToken = default);
    Task<PagedResult<UserListItemDto>> GetPagedUsersAsync(string? search, bool? isActive, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LookupItemDto>> GetLookupAsync(CancellationToken cancellationToken = default);
    Task<UserListItemDto> GetUserByIdAsync(long userId, CancellationToken cancellationToken = default);
    Task<UserListItemDto> CreateUserAsync(CreateUserRequestDto request, CancellationToken cancellationToken = default);
    Task<UserListItemDto> UpdateUserAsync(long userId, UpdateUserRequestDto request, CancellationToken cancellationToken = default);
    Task<UserListItemDto> UpdateUserStatusAsync(long userId, UpdateUserStatusRequestDto request, CancellationToken cancellationToken = default);
    Task ResetPasswordAsync(long userId, ResetUserPasswordRequestDto request, CancellationToken cancellationToken = default);
}
