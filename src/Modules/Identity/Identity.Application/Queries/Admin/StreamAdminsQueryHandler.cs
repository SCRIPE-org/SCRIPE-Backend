using System.Runtime.CompilerServices;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Streams admin list items matching the filter criteria.
/// Uses AstraFlow.Mediator <see cref="IStreamRequestHandler{TRequest,TResponse}"/>.
///
/// <para>
/// Each yielded item is projected from the repository's async enumerable —
/// no intermediate list buffering. The <see cref="StreamLoggingBehavior{TRequest,TResponse}"/>
/// wraps this handler to count items and log duration automatically.
/// </para>
/// </summary>
public sealed class StreamAdminsQueryHandler
    : IStreamRequestHandler<StreamAdminsQuery, AdminListResponse>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService? _dataScopeService;

    /// <summary>Initializes a new instance of <see cref="StreamAdminsQueryHandler"/>.</summary>
    public StreamAdminsQueryHandler(
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IDataScopeService? dataScopeService = null
    )
    {
        _adminRepository = adminRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
    }

    /// <summary>Streams admin list responses matching the filter query without full list buffering.</summary>
    public async IAsyncEnumerable<AdminListResponse> Handle(
        StreamAdminsQuery request,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        var isSystemProtected = _currentUser.IsSystemProtectedAdmin;
        var effectiveScope =
            _dataScopeService != null
                ? await _dataScopeService.GetEffectiveScopeAsync("admins.view", cancellationToken)
                : null;
        var accessibleTenantIds =
            _dataScopeService != null
                ? await _dataScopeService.GetAccessibleTenantIdsAsync(
                    "admins.view",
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
            var admin in _adminRepository
                .StreamFilteredAsync(
                    effectiveTenantId,
                    request.IsActive,
                    request.IsSuperAdmin,
                    request.Search,
                    cancellationToken
                )
                .WithCancellation(cancellationToken)
        )
        {
            if (
                accessibleTenantIds != null
                && (!admin.TenantId.HasValue || !accessibleTenantIds.Contains(admin.TenantId.Value))
            )
            {
                continue;
            }

            if (selfOnly && (!_currentUser.Id.HasValue || admin.Id != _currentUser.Id.Value))
            {
                continue;
            }

            if (
                !isSystemProtected
                && admin.IsProtected
                && admin.IsSuperAdmin
                && !admin.TenantId.HasValue
            )
            {
                continue;
            }

            yield return new AdminListResponse(
                Id: _idEncryption.Encrypt(admin.Id),
                Username: admin.Username ?? string.Empty,
                FirstName: admin.FirstName,
                LastName: admin.LastName,
                PhoneNumber: admin.PhoneNumber,
                Email: admin.Email,
                ProfileImageUrl: admin.ProfileImageUrl,
                IsActive: admin.IsActive,
                LastLoginAt: admin.LastLoginAt,
                CreatedAt: admin.CreatedAt,
                TenantId: admin.TenantId.HasValue
                    ? _idEncryption.Encrypt(admin.TenantId.Value)
                    : null,
                TenantName: admin.Tenant?.Name,
                IsSuperAdmin: admin.IsSuperAdmin,
                RoleNamesEn: admin
                    .AdminRoles.Select(ar => ar.Role?.NameEn ?? string.Empty)
                    .ToList(),
                RoleNamesAr: admin
                    .AdminRoles.Select(ar => ar.Role?.NameAr ?? string.Empty)
                    .ToList(),
                GroupNamesEn: [],
                GroupNamesAr: []
            );
        }
    }
}
