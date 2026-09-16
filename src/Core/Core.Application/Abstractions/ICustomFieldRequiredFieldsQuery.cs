namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module query used by Identity's two restriction-mutation paths --
/// <c>AssignPermissionsToRoleCommandHandler</c> and
/// <c>SetGroupRestrictionsCommandHandler</c> -- to enforce Tier 1 field-level-security
/// ruling R6: a currently REQUIRED custom field may not be added to a restricted-field
/// set. Without this half of the guard, a caller could restrict a field that a save can
/// never omit, producing a record that no holder of that role or group membership can
/// ever save (<c>SaveEntityCustomFieldValuesCommandHandler</c>'s required check has no
/// branch that treats "restricted from this caller" as satisfying "required").
///
/// Implemented by CustomFields, which owns <c>CustomField.IsRequired</c>. Identity never
/// references CustomFields directly -- no cross-module EF navigation/FK -- so this is the
/// same DI-abstraction seam <see cref="IEntityTypeRegistry"/> already established, used
/// here in the opposite direction (Identity is the consumer, not the owner).
/// </summary>
public interface ICustomFieldRequiredFieldsQuery
{
    /// <summary>
    /// Field keys, among currently active custom-field definitions on any entity type
    /// registered under <paramref name="permissionResource"/>, that are marked
    /// <c>IsRequired</c>. Matched case-insensitively against the restricted-field names a
    /// caller supplies, which are hand-typed. Never null; empty when the resource has no
    /// registered entity type or no required fields.
    /// </summary>
    Task<IReadOnlySet<string>> GetRequiredFieldKeysAsync(
        string permissionResource,
        CancellationToken ct
    );
}
