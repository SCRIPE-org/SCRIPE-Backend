using System.Text.Json;
using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Implements <see cref="IFieldRestrictionQuery"/> for CustomFields' Create/Update
/// handlers (Tier 1 ruling R6). Unions role-level and group-level restrictions the same
/// way the token-generation merge does -- but across every role and group in the system,
/// not just one caller's -- because the question here is "could ANYONE end up unable to
/// save this record", not "what does the current caller see".
/// </summary>
public sealed class FieldRestrictionQueryService : IFieldRestrictionQuery
{
    private static readonly IReadOnlySet<string> Empty = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    );

    private readonly IRolePermissionRepository _rolePermissions;
    private readonly IUserGroupRepository _userGroups;

    /// <summary>Initializes a new instance of <see cref="FieldRestrictionQueryService"/>.</summary>
    public FieldRestrictionQueryService(
        IRolePermissionRepository rolePermissions,
        IUserGroupRepository userGroups
    )
    {
        _rolePermissions = rolePermissions;
        _userGroups = userGroups;
    }

    /// <summary>Returns all field names restricted for the specified permission resource by any role or group.</summary>
    public async Task<IReadOnlySet<string>> GetFieldsRestrictedByAnyoneAsync(
        string permissionResource,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(permissionResource))
        {
            return Empty;
        }

        var restricted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var rolePermissions = await _rolePermissions.GetActiveWithRestrictedFieldsByResourceAsync(
            permissionResource,
            ct
        );
        foreach (var rolePermission in rolePermissions)
        {
            foreach (var field in ParseRestrictedFields(rolePermission.RestrictedFieldsJson))
            {
                restricted.Add(field);
            }
        }

        var groupRestrictions = await _userGroups.GetActiveRestrictionsByResourceAsync(
            permissionResource,
            ct
        );
        foreach (var groupRestriction in groupRestrictions)
        {
            foreach (var field in ParseRestrictedFields(groupRestriction.RestrictedFieldsJson))
            {
                restricted.Add(field);
            }
        }

        return restricted;
    }

    // Same shape as AdminSecurityService.ParseRestrictedFields -- deliberately not shared
    // between them: that one lives in Infrastructure and reads token-generation input
    // already loaded in memory; this one is a standalone Application-layer service with
    // no dependency on Infrastructure. Duplicating six lines here is cheaper than
    // introducing a cross-layer reference for it.
    private static IEnumerable<string> ParseRestrictedFields(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }
}
