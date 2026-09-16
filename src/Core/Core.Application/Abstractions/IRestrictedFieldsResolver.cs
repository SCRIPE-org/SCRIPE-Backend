namespace Core.Application.Abstractions;

/// <summary>
/// Resolves the field-level-security (FLS) restricted-field set for a resource, for the
/// current caller. Originally lived inline in <c>API.Filters.RestrictedFieldsAuthorizationFilter</c>
/// (Host/API) as the read-side-only resolver feeding <c>HttpContext.Items["RestrictedFields"]</c>
/// for <c>FieldProjectionMiddleware</c>. Relocated here, unchanged, so it can also be consumed on
/// the write path by <see cref="Core.Application.Behaviors.FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// without Core.Application depending on Host/API. See
/// <c>SCRIPE_FieldLevelSecurity_Write_Path_Finding.md</c> and its implementation plan for the
/// full reasoning behind reusing this exact resolver on the write side rather than building a
/// second one.
/// </summary>
public interface IRestrictedFieldsResolver
{
    /// <summary>
    /// Field names restricted for <paramref name="resource"/> for the current caller, matched
    /// case-insensitively downstream by consumers. Empty (never null) when the caller is the
    /// system-protected admin, or when no restriction is configured for this resource.
    /// </summary>
    Task<HashSet<string>> GetRestrictedFieldsAsync(string resource, CancellationToken ct = default);
}
