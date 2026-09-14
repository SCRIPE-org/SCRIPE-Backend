namespace Core.Application.Abstractions;

/// <summary>
/// Marker interface for AstraFlow commands whose public properties map 1:1 to named domain
/// fields (the majority write-handler shape per
/// <c>SCRIPE_FieldLevelSecurity_Write_Path_Finding.md</c> §10). When applied,
/// <see cref="Core.Application.Behaviors.FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// reflects over the command's public readable properties and rejects the write if any property
/// whose name matches a field-level-security restricted field for
/// <see cref="RestrictableResource"/> carries a non-default value.
///
/// A property counts as "restricted and being written" when its runtime value is not
/// <c>default(T)</c> for its declared type AND its name case-insensitively matches an entry in
/// the resource's restricted-field set.
///
/// Usage:
/// <code>
/// public record UpdateAdminCommand : ICommand&lt;Guid&gt;, IHasRestrictableFields
/// {
///     public string RestrictableResource =&gt; "admins";
///     public string? Email { get; init; }
/// }
/// </code>
/// </summary>
public interface IHasRestrictableFields
{
    /// <summary>
    /// The field-level-security resource key this command's properties are checked against
    /// (e.g. <c>"admins"</c>). Matches the resource key derived by
    /// <c>API.Filters.RestrictedFieldsAuthorizationFilter</c> on the read path -- lowercased
    /// controller name minus the <c>Controller</c> suffix, unless a <c>[Resource]</c> attribute
    /// overrides it.
    /// </summary>
    string RestrictableResource { get; }
}
