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
/// public record UpdateUserCommand : ICommand&lt;Guid&gt;, IHasRestrictableFields
/// {
///     public string RestrictableResource =&gt; "users";
///     public string? Email { get; init; }
/// }
/// </code>
/// </summary>
public interface IHasRestrictableFields
{
    /// <summary>
    /// The field-level-security resource key this command's properties are checked against
    /// (e.g. <c>"users"</c>). Matches the resource key derived by
    /// <c>API.Filters.RestrictedFieldsAuthorizationFilter</c> on the read path -- lowercased
    /// controller name minus the <c>Controller</c> suffix, unless a <c>[Resource]</c> attribute
    /// overrides it.
    /// </summary>
    string RestrictableResource { get; }

    /// <summary>
    /// All field-level-security resource keys enforced on this command's write path.
    /// Defaults to <see cref="RestrictableResource"/> for single-resource commands.
    /// Override when an endpoint unions multiple resources (e.g. <c>["apikeys", "integrations"]</c>).
    /// </summary>
    IReadOnlyList<string> RestrictableResources => [RestrictableResource];
}

/// <summary>
/// Declares alternate FLS field keys for a command property when the persisted/DTO/export schema
/// exposes a different field name (e.g. <c>ExpectedCloseDate</c> vs <c>TargetCloseDate</c>).
/// </summary>
[AttributeUsage(
    AttributeTargets.Property | AttributeTargets.Parameter,
    AllowMultiple = true,
    Inherited = true
)]
public sealed class RestrictableFieldAliasAttribute(params string[] aliases) : Attribute
{
    /// <summary>Alternate FLS field names mapped to this command property.</summary>
    public string[] Aliases { get; } = aliases ?? [];
}

/// <summary>
/// Marks a command dictionary property (e.g. <c>IReadOnlyDictionary&lt;string, string&gt;</c>) whose
/// submitted keys must be validated against FLS restricted fields by <c>FieldRestrictionEnforcementBehavior</c>.
/// </summary>
[AttributeUsage(
    AttributeTargets.Property | AttributeTargets.Parameter,
    AllowMultiple = false,
    Inherited = true
)]
public sealed class RestrictableFieldDictionaryAttribute : Attribute;

/// <summary>
/// Marks a non-nullable or non-CLR-default command property whose effective restricted-field comparison
/// is deferred to the handler against the loaded persisted entity (prevents false blocks on unmodified defaults
/// while enabling handler comparison against the existing DB value, e.g. <c>0m</c> vs existing amount).
/// </summary>
[AttributeUsage(
    AttributeTargets.Property | AttributeTargets.Parameter,
    AllowMultiple = false,
    Inherited = true
)]
public sealed class DeferRestrictedWriteCheckToHandlerAttribute : Attribute;
