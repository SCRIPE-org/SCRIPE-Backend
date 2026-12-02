using Core.Application.Abstractions;
using Core.Application.Search;

namespace Identity.Application.Services;

/// <summary>
/// Partial implementation of <see cref="IdentityAdminLookupProvider"/> providing lookup resolution and projection helpers.
/// </summary>
public sealed partial class IdentityAdminLookupProvider
{
    /// <summary>
    /// Resolves a stored admin reference by ID using the caller's exact authorized tenant scope,
    /// enforcing field-level visibility restrictions.
    /// </summary>
    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFields.GetRestrictedFieldsAsync("admins", ct);
        if (restricted.Overlaps(AdminProjectionFields))
        {
            return null;
        }

        if (!string.Equals(entityTypeKey, AdminKey, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var admin = await admins.GetLookupByIdAsync(entityId, scope.TenantIds, ct);

        return admin is null ? null : Project(admin);
    }

    /// <summary>
    /// Batch-resolves admins by email or username natural key within the caller's authorized tenant scope.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, EntityLookupRow>> ResolveByNaturalKeysBatchAsync(
        string entityTypeKey,
        IReadOnlyList<string> naturalKeys,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var result = new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);
        if (
            !string.Equals(entityTypeKey, AdminKey, StringComparison.OrdinalIgnoreCase)
            || naturalKeys.Count == 0
        )
        {
            return result;
        }

        var restricted = await restrictedFields.GetRestrictedFieldsAsync("admins", ct);
        if (restricted.Overlaps(AdminSearchOrProjectionFields))
        {
            return result;
        }

        var cleanKeys = naturalKeys
            .Where(k =>
                !string.IsNullOrWhiteSpace(k)
                && !Core.Application.DataExchange.SpreadsheetValueNormalizer.LooksLikeRawGuid(k)
            )
            .Select(k => k.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(200)
            .ToList();

        if (cleanKeys.Count == 0)
        {
            return result;
        }

        var matches = await admins.GetLookupByNaturalKeysAsync(cleanKeys, scope.TenantIds, ct);
        foreach (var key in cleanKeys)
        {
            var found = matches.FirstOrDefault(a =>
                string.Equals(a.Email, key, StringComparison.OrdinalIgnoreCase)
                || string.Equals(a.Username, key, StringComparison.OrdinalIgnoreCase)
            );
            if (found is not null)
            {
                result[key] = Project(found);
            }
        }

        return result;
    }

    private static EntityLookupRow Project(Domain.Entities.Admin admin) =>
        new(
            new EntityLookupItem(
                admin.Id,
                BuildDisplayName(admin.FirstName, admin.LastName, admin.Username, admin.Id),
                // Expose username only; exclude contactable PII, roles, and elevation metadata.
                admin.Username,
                IsActive: admin.IsActive
            ),
            // Keep null TenantId intact for platform rows so EntityLookupScope.Permits excludes them cleanly.
            admin.TenantId
        );

    private static readonly HashSet<string> AdminProjectionFields = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        nameof(Domain.Entities.Admin.FirstName),
        nameof(Domain.Entities.Admin.LastName),
        nameof(Domain.Entities.Admin.Username),
        nameof(Domain.Entities.Admin.IsActive),
    };

    private static readonly HashSet<string> AdminSearchOrProjectionFields = new(
        AdminProjectionFields,
        StringComparer.OrdinalIgnoreCase
    )
    {
        nameof(Domain.Entities.Admin.Email),
    };

    private static string BuildDisplayName(string? first, string? last, string? username, Guid id)
    {
        var name = $"{first} {last}".Trim();
        if (name.Length > 0)
        {
            return name;
        }

        return string.IsNullOrWhiteSpace(username) ? id.ToString() : username;
    }
}
