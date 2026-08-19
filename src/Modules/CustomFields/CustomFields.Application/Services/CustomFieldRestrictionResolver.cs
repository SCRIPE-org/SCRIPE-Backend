using Core.Application.Abstractions;
using CustomFields.Application.Abstractions;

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

    public CustomFieldRestrictionResolver(ICurrentUser currentUser)
    {
        _currentUser = currentUser;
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

        if (!_currentUser.RestrictedFields.TryGetValue(permissionResource, out var fields))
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

    public bool IsRestricted(string permissionResource, string fieldKey)
    {
        if (string.IsNullOrWhiteSpace(fieldKey))
        {
            return false;
        }

        return GetRestrictedKeys(permissionResource).Contains(fieldKey);
    }
}
