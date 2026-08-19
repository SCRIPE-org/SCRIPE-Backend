namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module query used by CustomFields' <c>CreateCustomFieldCommandHandler</c> and
/// <c>UpdateCustomFieldCommandHandler</c> to enforce Tier 1 field-level-security ruling
/// R6 from the other direction: a field may not be marked <c>IsRequired</c> while it is
/// currently restricted by ANY role or user-group, anywhere in the system -- not merely
/// for the admin performing this edit. The check must be global rather than
/// caller-scoped, because the definition being edited is not the same admin whose role
/// or group holds the restriction; scoping to the caller would miss the exact
/// configuration this guard exists to prevent.
///
/// Implemented by Identity, which owns <c>RolePermission.RestrictedFieldsJson</c> and
/// <c>UserGroupRestriction</c>. See <see cref="ICustomFieldRequiredFieldsQuery"/> for the
/// matching query in the opposite direction.
/// </summary>
public interface IFieldRestrictionQuery
{
    /// <summary>
    /// Field keys currently restricted by any active role permission or user-group
    /// restriction for <paramref name="permissionResource"/>, across every tenant.
    /// Deliberately not tenant-scoped: making a field required is the riskier of the two
    /// directions this ruling guards (it can produce a record nobody holding the
    /// restriction can ever save), so this check is conservative by design -- it may
    /// occasionally block a required-flag change over a restriction in an unrelated
    /// tenant, which is a usability cost, never a correctness one. Matched
    /// case-insensitively. Never null; empty when nothing restricts this resource.
    /// </summary>
    Task<IReadOnlySet<string>> GetFieldsRestrictedByAnyoneAsync(
        string permissionResource,
        CancellationToken ct
    );
}
