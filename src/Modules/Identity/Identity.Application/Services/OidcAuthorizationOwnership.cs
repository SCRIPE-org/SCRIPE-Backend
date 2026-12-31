using System.Collections.Immutable;
using System.Text.Json;
using Core.Application.Authorization;

namespace Identity.Application.Services;

/// <summary>
/// Strict ownership and scope-containment predicates for OpenIddict permanent authorizations.
/// Missing or malformed <c>principalType</c> / <c>tenantId</c> properties always fail closed.
/// </summary>
public static class OidcAuthorizationOwnership
{
    /// <summary>
    /// Verifies that an authorization's subject, <c>principalType</c>, and <c>tenantId</c>
    /// properties strictly match the expected signed-in principal.
    /// </summary>
    public static bool Matches(
        string? authorizationSubject,
        ImmutableDictionary<string, JsonElement> properties,
        Guid expectedSubjectId,
        string expectedPrincipalType,
        Guid? expectedTenantId
    )
    {
        if (expectedSubjectId == Guid.Empty || !AccountPrincipalTypes.IsValidFamily(expectedPrincipalType))
            return false;

        if (
            expectedPrincipalType == AccountPrincipalTypes.CustomerAccount
            && (!expectedTenantId.HasValue || expectedTenantId.Value == Guid.Empty)
        )
        {
            return false;
        }

        if (
            !Guid.TryParse(authorizationSubject, out var subjectGuid)
            || subjectGuid != expectedSubjectId
        )
        {
            return false;
        }

        if (!TryReadStringProperty(properties, OidcGrantConstants.AuthorizationPrincipalTypeProperty, out var storedPrincipalType))
            return false;

        if (!string.Equals(storedPrincipalType, expectedPrincipalType, StringComparison.Ordinal))
            return false;

        if (!TryReadStringProperty(properties, OidcGrantConstants.AuthorizationTenantProperty, out var storedTenantId))
            return false;

        if (expectedTenantId.HasValue && expectedTenantId.Value != Guid.Empty)
        {
            return string.Equals(
                storedTenantId,
                FormatTenantProperty(expectedTenantId),
                StringComparison.OrdinalIgnoreCase
            );
        }

        return storedTenantId.Length == 0;
    }

    /// <summary>
    /// Formats a tenant ID for OpenIddict authorization <c>Properties</c>.
    /// </summary>
    public static string FormatTenantProperty(Guid? tenantId) =>
        tenantId.HasValue && tenantId.Value != Guid.Empty
            ? tenantId.Value.ToString("D")
            : string.Empty;

    /// <summary>
    /// Returns true when every requested scope is already contained in <paramref name="grantedScopes"/>.
    /// </summary>
    public static bool CoversAllScopes(
        IEnumerable<string> grantedScopes,
        IEnumerable<string> requestedScopes
    )
    {
        var granted = new HashSet<string>(grantedScopes, StringComparer.Ordinal);
        return requestedScopes.All(granted.Contains);
    }

    /// <summary>
    /// Reads a JSON string property from OpenIddict authorization properties.
    /// </summary>
    public static bool TryReadStringProperty(
        ImmutableDictionary<string, JsonElement> properties,
        string key,
        out string value
    )
    {
        value = string.Empty;
        if (!properties.TryGetValue(key, out var element))
            return false;

        if (element.ValueKind != JsonValueKind.String)
            return false;

        value = element.GetString() ?? string.Empty;
        return true;
    }
}
