using System.Runtime.CompilerServices;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Filtered streaming query support for <see cref="AdminRepository"/>.
/// </summary>
public partial class UserRepository
{
    /// <inheritdoc />
    public async IAsyncEnumerable<global::Identity.Domain.Entities.User> StreamFilteredAsync(
        Guid? tenantId,
        bool? isActive,
        bool? isSuperAdmin,
        string? search,
        [EnumeratorCancellation] CancellationToken cancellationToken = default
    )
    {
        var query = AsNoTracking()
            .Where(a => !a.IsDeleted)
            .Where(a => tenantId == null || a.TenantId == tenantId)
            .Where(a => isActive == null || a.IsActive == isActive)
            .Where(a => isSuperAdmin == null || a.IsSuperAdmin == isSuperAdmin);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLowerInvariant();
            query = query.Where(a =>
                (a.Username != null && a.Username.ToLower().Contains(s))
                || (a.FirstName != null && a.FirstName.ToLower().Contains(s))
                || (a.LastName != null && a.LastName.ToLower().Contains(s))
                || (a.Email != null && a.Email.ToLower().Contains(s))
            );
        }

        await foreach (
            var admin in query
                .OrderBy(a => a.Username)
                .AsAsyncEnumerable()
                .WithCancellation(cancellationToken)
        )
        {
            yield return admin;
        }
    }
}
