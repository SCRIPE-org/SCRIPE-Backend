using Core.Application.Abstractions;
using Core.Application.DataExchange;
using CustomFields.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Services;

/// <summary>
/// Reads the caller's restricted-field configuration from the canonical source and scopes
/// it to one host permission resource. See <see cref="ICustomFieldRestrictionResolver"/>
/// for why this is a handler-level control rather than middleware.
/// </summary>
public sealed class CustomFieldRestrictionResolver : ICustomFieldRestrictionResolver
{
    /// <summary>
    /// Shared empty result. Returned on every no-restriction path so the common case
    /// allocates nothing -- these handlers run once per table page render.
    /// </summary>
    private static readonly IReadOnlySet<string> Empty = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    );

    private readonly ICurrentUser _currentUser;
    private readonly ILogger<CustomFieldRestrictionResolver> _logger;
    private readonly IFieldRestrictionQuery? _restrictionQuery;

    public CustomFieldRestrictionResolver(
        ICurrentUser currentUser,
        ILogger<CustomFieldRestrictionResolver> logger,
        IFieldRestrictionQuery? restrictionQuery = null
    )
    {
        _currentUser = currentUser;
        _logger = logger;
        _restrictionQuery = restrictionQuery;
    }

    public IReadOnlySet<string> GetRestrictedKeys(string permissionResource)
    {
        // Mirrors FieldProjectionMiddleware's own first check: the system-protected admin
        // is the one principal never subject to field restriction. Deliberately the same
        // exemption, not a new policy -- if that exemption is ever revisited it must be
        // revisited in both places, and this comment is the pointer between them.
        if (_currentUser.IsSystemProtectedAdmin)
        {
            return Empty;
        }

        // A caller reaching here has already passed the entity type's own permission
        // check, so the resource string came from IEntityTypeRegistry and cannot be blank.
        // Guarded anyway, and deliberately fail-OPEN: an unknown resource means "no
        // restriction recorded for it", which is what the shipped mechanism does with the
        // same input. Failing closed here would hide every custom field on any entity type
        // whose resource was mistyped -- a silent, total data blackout presented as
        // security. The fail-closed decision belongs on the WRITE path (ruling R5), where
        // the cost of being wrong is inverted.
        if (string.IsNullOrWhiteSpace(permissionResource))
        {
            return Empty;
        }

        // CurrentUserService returns the cache's result directly, so a permission-cache
        // failure surfaces here as NULL rather than as an exception -- reachable, not
        // theoretical (`_cachedRestrictedFields ??= _permissionCache...` with no
        // null-coalesce on the result).
        //
        // Treated as "no restrictions", matching the shipped response middleware
        // exactly: it reads the same property and applies nothing when it is empty. The
        // two tiers MUST agree, because a resolver that failed closed while the
        // middleware failed open would hide fields on one surface and show them on
        // another during the same outage.
        //
        // Logged rather than swallowed, because the honest description of this state is
        // "field-level security is not being enforced right now" and that must be
        // observable. Whether the product should instead fail CLOSED on a cache outage
        // is a product-wide availability decision, not one a feature slice may take --
        // recorded in SCRIPE_FieldLevelSecurity_Write_Path_Finding.md.
        var configured =
            _currentUser.RestrictedFields ?? DataExchangeAmbientContext.Current?.RestrictedFields;
        if (configured is null)
        {
            _logger.LogWarning(
                "FLS: restricted-field configuration was unavailable for resource {Resource}; "
                    + "no custom-field restriction is being applied to this request",
                permissionResource
            );
            return Empty;
        }

        if (!configured.TryGetValue(permissionResource, out var fields))
        {
            return Empty;
        }

        if (fields is null || fields.Count == 0)
        {
            return Empty;
        }

        // Copied into a case-insensitive set rather than returned as-is: the source is a
        // List<string> of hand-typed names, so every consumer would otherwise repeat a
        // linear, case-sensitive scan per field per row.
        return new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<(bool IsAvailable, IReadOnlySet<string> RestrictedKeys)> ResolveStrictAsync(
        string permissionResource,
        CancellationToken ct = default
    )
    {
        if (_currentUser.IsSystemProtectedAdmin)
        {
            return (true, Empty);
        }

        if (string.IsNullOrWhiteSpace(permissionResource))
        {
            return (false, Empty);
        }

        var configured =
            _currentUser.RestrictedFields ?? DataExchangeAmbientContext.Current?.RestrictedFields;
        if (configured is not null)
        {
            if (
                !configured.TryGetValue(permissionResource, out var fields)
                || fields is null
                || fields.Count == 0
            )
            {
                return (true, Empty);
            }

            return (true, new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase));
        }

        if (_restrictionQuery is not null)
        {
            _logger.LogWarning(
                "FLS: restricted-field cache unavailable for resource {Resource}; falling back to conservative DB restriction lookup.",
                permissionResource
            );
            var conservative = await _restrictionQuery.GetFieldsRestrictedByAnyoneAsync(
                permissionResource,
                ct
            );
            var normalized = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var key in conservative)
            {
                if (string.IsNullOrWhiteSpace(key))
                    continue;
                var trimmed = key.Trim();
                normalized.Add(
                    trimmed.StartsWith("cf:", StringComparison.OrdinalIgnoreCase)
                        ? trimmed[3..]
                        : trimmed
                );
            }
            return (true, normalized);
        }

        _logger.LogError(
            "FLS: restricted-field configuration and DB fallback are both unavailable for resource {Resource}; failing closed.",
            permissionResource
        );
        return (false, Empty);
    }

    public bool IsRestricted(string permissionResource, string fieldKey)
    {
        if (string.IsNullOrWhiteSpace(fieldKey))
        {
            return false;
        }

        return GetRestrictedKeys(permissionResource).Contains(fieldKey);
    }
}
