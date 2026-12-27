using Core.Application.Abstractions;
using Core.Application.Search;

namespace Identity.Application.Services;

/// <summary>
/// Partial implementation of <see cref="IdentityUserLookupProvider"/> providing lookup resolution and projection helpers.
/// </summary>
public sealed partial class IdentityUserLookupProvider
{
    /// <summary>
    /// Resolves a stored user reference by ID using the caller's exact authorized tenant scope,
    /// enforcing field-level visibility restrictions.
    /// </summary>
    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFields.GetRestrictedFieldsAsync("users", ct);
        if (restricted.Overlaps(UserProjectionFields))
        {
            return null;
        }

        if (!string.Equals(entityTypeKey, UserKey, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var user = await users.GetLookupByIdAsync(entityId, scope.TenantIds, ct);

        return user is null ? null : Project(user);
    }

    /// <summary>
    /// Batch-resolves users by email or username natural key within the caller's authorized tenant scope.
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
            !string.Equals(entityTypeKey, UserKey, StringComparison.OrdinalIgnoreCase)
            || naturalKeys.Count == 0
        )
        {
            return result;
        }

        var restricted = await restrictedFields.GetRestrictedFieldsAsync("users", ct);
        if (restricted.Overlaps(UserSearchOrProjectionFields))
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

        var matches = await users.GetLookupByNaturalKeysAsync(cleanKeys, scope.TenantIds, ct);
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

    private static EntityLookupRow Project(Domain.Entities.User user) =>
        new(
            new EntityLookupItem(
                user.Id,
                BuildDisplayName(user.FirstName, user.LastName, user.Username, user.Id),
                // Expose username only; exclude contactable PII, roles, and elevation metadata.
                user.Username,
                IsActive: user.IsActive
            ),
            // Keep null TenantId intact for platform rows so EntityLookupScope.Permits excludes them cleanly.
            user.TenantId
        );

    private static readonly HashSet<string> UserProjectionFields = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        nameof(Domain.Entities.User.FirstName),
        nameof(Domain.Entities.User.LastName),
        nameof(Domain.Entities.User.Username),
        nameof(Domain.Entities.User.IsActive),
    };

    private static readonly HashSet<string> UserSearchOrProjectionFields = new(
        UserProjectionFields,
        StringComparer.OrdinalIgnoreCase
    )
    {
        nameof(Domain.Entities.User.Email),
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
