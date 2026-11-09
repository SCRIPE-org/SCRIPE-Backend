using System.Runtime.CompilerServices;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Streams admin list items matching the filter criteria.
/// Uses AstraFlow v1.6.0 <see cref="IStreamRequestHandler{TRequest,TResponse}"/>.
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

    public async IAsyncEnumerable<AdminListResponse> Handle(
        StreamAdminsQuery request,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        // Scope to the requesting tenant if not a system-protected admin
        var effectiveTenantId =
            request.TenantId
            ?? (!_currentUser.IsSystemProtectedAdmin ? _currentUser.TenantId : null);

        // Build query — push filters to DB via IQueryable
        var query = _adminRepository
            .AsNoTracking()
            .Where(a => !a.IsDeleted)
            .Where(a => effectiveTenantId == null || a.TenantId == effectiveTenantId)
            .Where(a => request.IsActive == null || a.IsActive == request.IsActive)
            .Where(a => request.IsSuperAdmin == null || a.IsSuperAdmin == request.IsSuperAdmin);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var s = request.Search.ToLower();
            query = query.Where(a =>
                (a.Username != null && a.Username.ToLower().Contains(s))
                || (a.FirstName != null && a.FirstName.ToLower().Contains(s))
                || (a.LastName != null && a.LastName.ToLower().Contains(s))
                || (a.Email != null && a.Email.ToLower().Contains(s))
            );
        }

        // AsAsyncEnumerable() streams from EF Core without buffering
        await foreach (
            var admin in query
                .OrderBy(a => a.Username)
                .AsAsyncEnumerable()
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
