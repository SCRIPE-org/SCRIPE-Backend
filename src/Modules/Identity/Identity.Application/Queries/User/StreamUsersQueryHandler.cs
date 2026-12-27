using System.Runtime.CompilerServices;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.User;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.User;

/// <summary>
/// Streams user list items matching the filter criteria.
/// Uses AstraFlow.Mediator <see cref="IStreamRequestHandler{TRequest,TResponse}"/>.
///
/// <para>
/// Each yielded item is projected from the repository's async enumerable —
/// no intermediate list buffering. The <see cref="StreamLoggingBehavior{TRequest,TResponse}"/>
/// wraps this handler to count items and log duration automatically.
/// </para>
/// </summary>
public sealed class StreamUsersQueryHandler
    : IStreamRequestHandler<StreamUsersQuery, UserListResponse>
{
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService? _dataScopeService;

    /// <summary>Initializes a new instance of <see cref="StreamUsersQueryHandler"/>.</summary>
    public StreamUsersQueryHandler(
        IUserRepository userRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IDataScopeService? dataScopeService = null
    )
    {
        _userRepository = userRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
    }

    /// <summary>Streams user list responses matching the filter query without full list buffering.</summary>
    public async IAsyncEnumerable<UserListResponse> Handle(
        StreamUsersQuery request,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        var isSystemProtected = _currentUser.IsSystemProtectedUser;
        var effectiveScope =
            _dataScopeService != null
                ? await _dataScopeService.GetEffectiveScopeAsync("users.view", cancellationToken)
                : null;
        var accessibleTenantIds =
            _dataScopeService != null
                ? await _dataScopeService.GetAccessibleTenantIdsAsync(
                    "users.view",
                    cancellationToken
                )
                : null;

        if (accessibleTenantIds != null && accessibleTenantIds.Count == 0)
        {
            yield break;
        }

        Guid? effectiveTenantId;
        if (accessibleTenantIds != null)
        {
            if (request.TenantId.HasValue)
            {
                if (!accessibleTenantIds.Contains(request.TenantId.Value))
                {
                    yield break;
                }

                effectiveTenantId = request.TenantId.Value;
            }
            else
            {
                effectiveTenantId = accessibleTenantIds.Count == 1 ? accessibleTenantIds[0] : null;
            }
        }
        else if (isSystemProtected)
        {
            effectiveTenantId = request.TenantId;
        }
        else
        {
            if (!_currentUser.TenantId.HasValue)
            {
                yield break;
            }

            if (request.TenantId.HasValue && request.TenantId.Value != _currentUser.TenantId.Value)
            {
                yield break;
            }

            effectiveTenantId = _currentUser.TenantId.Value;
        }

        var selfOnly = string.Equals(
            effectiveScope,
            DataScope.Own,
            StringComparison.OrdinalIgnoreCase
        );

        // Stream filtered records from repository without exposing EF Core to Application layer
        await foreach (
            var user in _userRepository
                .StreamFilteredAsync(
                    effectiveTenantId,
                    request.IsActive,
                    request.IsSuperUser,
                    request.Search,
                    cancellationToken
                )
                .WithCancellation(cancellationToken)
        )
        {
            if (
                accessibleTenantIds != null
                && (!user.TenantId.HasValue || !accessibleTenantIds.Contains(user.TenantId.Value))
            )
            {
                continue;
            }

            if (selfOnly && (!_currentUser.Id.HasValue || user.Id != _currentUser.Id.Value))
            {
                continue;
            }

            if (
                !isSystemProtected
                && user.IsProtected
                && user.IsSuperUser
                && !user.TenantId.HasValue
            )
            {
                continue;
            }

            yield return new UserListResponse(
                Id: _idEncryption.Encrypt(user.Id),
                Username: user.Username ?? string.Empty,
                FirstName: user.FirstName,
                LastName: user.LastName,
                PhoneNumber: user.PhoneNumber,
                Email: user.Email,
                ProfileImageUrl: user.ProfileImageUrl,
                IsActive: user.IsActive,
                LastLoginAt: user.LastLoginAt,
                CreatedAt: user.CreatedAt,
                TenantId: user.TenantId.HasValue
                    ? _idEncryption.Encrypt(user.TenantId.Value)
                    : null,
                TenantName: user.Tenant?.Name,
                IsSuperUser: user.IsSuperUser,
                RoleNamesEn: user
                    .UserRoles.Select(ar => ar.Role?.NameEn ?? string.Empty)
                    .ToList(),
                RoleNamesAr: user
                    .UserRoles.Select(ar => ar.Role?.NameAr ?? string.Empty)
                    .ToList(),
                GroupNamesEn: [],
                GroupNamesAr: []
            );
        }
    }
}
