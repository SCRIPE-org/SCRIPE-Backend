namespace CustomFields.Application.Abstractions;

/// <summary>
/// Tier 1 field-level security for custom fields (pre-plan ruling R1).
///
/// Answers one question: which of an entity type's custom-field KEYS is the current
/// caller not allowed to see? The answer varies per caller and per field only -- never
/// per record -- which is exactly why this is affordable while P-1 (per-record read
/// authorization) is not. Resolve once per request, apply to every row.
///
/// WHY THIS EXISTS RATHER THAN REUSING THE RESPONSE MIDDLEWARE
/// ----------------------------------------------------------
/// The shipped mechanism (FieldProjectionMiddleware) strips restricted fields from the
/// serialized response by property NAME, and derives its resource from the URL path. Two
/// consequences, both verified, both fatal for custom fields:
///
///  1. Custom-field values are served from /api/v1/custom-fields/values/..., so the
///     middleware resolves the resource to "custom-fields" and never to the OWNER entity
///     type's resource ("admins", "person-profiles", ...). A restriction configured against
///     the host permission cannot reach the value, and the custom-fields route is a
///     read-around for any host restriction naming the same field.
///  2. The form-shaped read returns a LIST of EntityCustomFieldValueResponse, where the
///     field's key is a property VALUE (`Key`) and the datum sits under `Value`. There is
///     no property named after the field, so name-matching cannot target it at all. Only
///     the table-shaped read (a dictionary keyed by field key) is even addressable that way.
///
/// So enforcement belongs in the handlers, which already resolve the owner entity type's
/// PermissionResource for their own permission check. This resolver is that lookup, kept
/// behind an interface so the product-wide field-level-security fix can absorb it later
/// without touching call sites.
///
/// WHY NOT IN MIDDLEWARE, EVEN AS A SECOND LAYER
/// ---------------------------------------------
/// P-7: no integration test in this repo exercises the ASP.NET authorization pipeline --
/// every one constructs controllers directly with a test principal whose permission check
/// returns true unconditionally. A guard placed only in middleware therefore cannot be
/// proven by anything this repo can run, which is the precise shape of false-green this
/// programme has been caught by six times. A handler-level guard is drivable by a unit
/// test with a substituted ICurrentUser, so that is where the control lives.
/// </summary>
public interface ICustomFieldRestrictionResolver
{
    /// <summary>
    /// The custom-field keys this caller may not see for the given host permission
    /// resource. Empty means no restriction applies.
    ///
    /// <paramref name="permissionResource"/> is the OWNER entity type's resource, taken
    /// from IEntityTypeRegistry (e.g. "person-profiles") -- the same value the caller's own
    /// permission check uses. Never the literal "custom-fields".
    ///
    /// Matching is case-insensitive: restricted field names are hand-typed by an admin in
    /// a free-text tag input, and the shipped middleware compares them with
    /// OrdinalIgnoreCase. Diverging here would mean a field that the table hides and the
    /// form shows, decided by capitalisation.
    /// </summary>
    IReadOnlySet<string> GetRestrictedKeys(string permissionResource);

    /// <summary>
    /// Whether one field key is restricted for this caller. Equivalent to a lookup in
    /// <see cref="GetRestrictedKeys"/>; provided so a caller filtering a single value does
    /// not have to materialise the set.
    /// </summary>
    bool IsRestricted(string permissionResource, string fieldKey);

    /// <summary>
    /// Resolves restricted keys strictly for security-critical batch/data-exchange flows:
    /// prefers caller/ambient configuration, falls back to DB-backed restriction lookup when
    /// available, and signals <c>IsAvailable = false</c> so callers fail closed if restrictions
    /// cannot be verified.
    /// </summary>
    Task<(bool IsAvailable, IReadOnlySet<string> RestrictedKeys)> ResolveStrictAsync(
        string permissionResource,
        CancellationToken ct = default
    ) => Task.FromResult((true, GetRestrictedKeys(permissionResource)));
}
