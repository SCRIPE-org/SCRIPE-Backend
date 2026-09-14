namespace Core.Application.Abstractions;

/// <summary>
/// Marker interface for AstraFlow commands that write through a dynamic/collection shape --
/// full-replace-with-omission-clears surfaces such as
/// <c>SaveEntityCustomFieldValuesCommandHandler</c> -- where no per-property reflection can see
/// the individual field names being written at all (finding §4b/§10's "FR" shape). When applied,
/// <see cref="Core.Application.Behaviors.FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// refuses the entire write, full stop, the instant the resolved resource has ANY field-level-security
/// restricted field configured -- there is no way to tell, from the command shape alone, whether the
/// restricted field is actually one of the keys present in this particular write, so no partial
/// credit is possible. See <see cref="IHasRestrictableFields"/> for the precise, per-property
/// alternative used where the command shape supports it.
///
/// Usage:
/// <code>
/// public record SaveEntityCustomFieldValuesCommand : ICommand, IBlanketRestrictedWrite
/// {
///     public string RestrictableResource =&gt; "custom-fields";
///     public Dictionary&lt;string, object?&gt; Values { get; init; } = new();
/// }
/// </code>
/// </summary>
public interface IBlanketRestrictedWrite
{
    /// <summary>
    /// The field-level-security resource key checked for any restriction at all. See
    /// <see cref="IHasRestrictableFields.RestrictableResource"/> for the same convention.
    /// </summary>
    string RestrictableResource { get; }
}
