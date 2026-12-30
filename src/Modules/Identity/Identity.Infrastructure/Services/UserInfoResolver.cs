using Core.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Resolves scoped user contact information for cross-module workflows.
/// </summary>
public sealed class UserInfoResolver : IUserInfoResolver
{
    private readonly IUserRepository _userRepository;
    private readonly IDataScopeService _dataScopeService;

    /// <summary>
    /// Initializes a new instance of <see cref="UserInfoResolver"/>.
    /// </summary>
    public UserInfoResolver(IUserRepository userRepository, IDataScopeService dataScopeService)
    {
        _userRepository = userRepository;
        _dataScopeService = dataScopeService;
    }

    /// <inheritdoc />
    public async Task<UserBasicInfo?> GetAccessibleActiveUserAsync(
        Guid userId,
        string permissionCode,
        CancellationToken ct = default
    )
    {
        var user = await _userRepository.GetByIdIgnoreFiltersAsync(userId, ct);
        if (user is null || user.IsDeleted || !user.IsActive)
            return null;

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            permissionCode,
            ct
        );

        if (!CanAccessUser(user, accessibleTenantIds))
            return null;

        return new UserBasicInfo(
            user.Id,
            user.Username,
            BuildDisplayName(user),
            user.Email,
            user.TenantId,
            user.Tenant?.Name,
            user.TenantId is null && user.IsSuperUser
        );
    }

    private static bool CanAccessUser(
        global::Identity.Domain.Entities.User user,
        IReadOnlyList<Guid>? accessibleTenantIds
    )
    {
        // Null means true platform scope. Platform users are visible only in this scope.
        if (accessibleTenantIds is null)
            return true;

        if (!user.TenantId.HasValue)
            return false;

        return accessibleTenantIds.Contains(user.TenantId.Value);
    }

    private static string BuildDisplayName(global::Identity.Domain.Entities.User user)
    {
        var name = $"{user.FirstName ?? string.Empty} {user.LastName ?? string.Empty}".Trim();
        return string.IsNullOrWhiteSpace(name) ? user.Username : name;
    }

    /// <inheritdoc />
    public async Task<Guid?> GetPlatformSuperUserIdAsync(CancellationToken ct = default)
    {
        var user = await _userRepository.GetProtectedUserAsync(null, ct);
        return user is { IsSuperUser: true, IsDeleted: false } ? user.Id : null;
    }

    /// <inheritdoc />
    public async Task<bool> IsActiveUserAsync(Guid userId, CancellationToken ct = default)
    {
        if (userId == Guid.Empty)
            return false;

        var user = await _userRepository.GetByIdIgnoreFiltersAsync(userId, ct);
        return user is { IsDeleted: false, IsActive: true };
    }
}
