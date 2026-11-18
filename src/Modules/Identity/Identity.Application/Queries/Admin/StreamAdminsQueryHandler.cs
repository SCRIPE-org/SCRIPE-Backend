using System.Runtime.CompilerServices;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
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

    /// <summary>Initializes a new instance of <see cref="StreamAdminsQueryHandler"/>.</summary>
    public StreamAdminsQueryHandler(
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _adminRepository = adminRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    /// <summary>Streams admin list responses matching the filter query without full list buffering.</summary>
    public async IAsyncEnumerable<AdminListResponse> Handle(
        StreamAdminsQuery request,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        // Scope to the requesting tenant if not a system-protected admin
        var effectiveTenantId =
            request.TenantId
            ?? (!_currentUser.IsSystemProtectedAdmin ? _currentUser.TenantId : null);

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
