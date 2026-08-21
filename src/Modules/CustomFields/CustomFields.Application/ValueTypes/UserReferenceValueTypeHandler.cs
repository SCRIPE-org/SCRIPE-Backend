using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 4. A reference to a person who can log in — "assigned to", "reviewed by", "account manager".
/// Mechanically identical to <see cref="EntityReferenceValueTypeHandler"/>, which it extends rather
/// than copies, so that every security-critical step (shape, registration, decryption, and the
/// <see cref="IEntityReadAuthorizer"/> gate) exists exactly once for both types. It overrides three
/// things and nothing else: its enum member, its Descriptor's label, and its target allowlist.
///
/// <para>
/// WHY THIS IS A DISTINCT TYPE AND NOT "EntityReference pinned to an identity entity type at
/// configuration time". Three reasons, in order of weight.
/// </para>
///
/// <para>
/// FIRST, THE ALLOWLIST IS A SECURITY DECISION, AND ONLY CODE CAN OWN IT. Pinning-by-configuration
/// puts the target type in data an admin types into a definition, which means the set of legal targets
/// is whatever passed validation that day. It would then be perfectly possible to define a "Reviewer"
/// field pointing at <c>identity.theme</c> — a shared marketplace catalog row with NO tenant scoping
/// whatsoever, whose existence check answers "this row exists" without ever answering "in your tenant".
/// <c>IdentityEntityExistenceChecker</c>'s own comment records that hazard and names this exact wave
/// as the moment it becomes load-bearing. As a distinct handler the allowlist is
/// <see cref="AllowedTargetKeys"/> — a code constant, reviewable in a diff, and killable by a test.
/// </para>
///
/// <para>
/// SECOND, THE ENUM MEMBER IS DURABLE PER-VALUE DATA. The stored integer says what the value MEANT
/// when it was written, independently of a definition that may since have been re-pointed. A value
/// written under a pinned EntityReference would be indistinguishable, at the row level, from any other
/// EntityReference — so "which of our fields hold references to people" would become a question you
/// could only answer by joining to definitions and reading a config string, and could not answer at all
/// for historical values whose definition has moved on.
/// </para>
///
/// <para>
/// THIRD, THE TWO TYPES NEED DIFFERENT THINGS FROM THE DEFINITION, AND ONE OF THEM NEEDS NOTHING.
/// EntityReference has no per-definition target configuration yet (see its own doc comment for why
/// claiming <c>CustomField.Options</c> was refused), so its target type must arrive with each value and
/// its UI cannot yet know what to offer. UserReference has no such gap: its target set is statically
/// known, so a picker can be built against it today with no definition-level configuration at all. A
/// single handler covering both would have to branch internally on which mode it was in, which is these
/// two classes again, with worse names and one shared mutable assumption.
/// </para>
///
/// <para>
/// WHY THE ALLOWLIST IS EXACTLY ONE KEY. <c>identity.user</c> has a NON-NULLABLE <c>TenantId</c>: every
/// user row belongs to exactly one tenant and is reachable only through that tenant's ambient filter,
/// so both the write gate and the resolve path are tenant-safe by construction. Each of the three keys
/// left out is left out for a reason, not for lack of time:
/// </para>
///
/// <list type="bullet">
///   <item><c>identity.admin</c> — <c>Admin.TenantId</c> is NULLABLE and a platform super admin has
///         none, so an admin row can sit outside every tenant filter. Admitting it would mean the
///         existence gate could approve a reference to a row that is not in the caller's tenant at all,
///         which is the single property a reference target must never have. Admitting it later requires
///         a tenant-bound existence path for admins first, not a one-line addition here.</item>
///   <item><c>identity.theme</c> — no tenant scoping at all, and not a person. Excluded twice over.</item>
///   <item><c>identity.user-group</c> — tenant-scoped and safe, but a group is not a user. A field
///         typed "UserReference" that resolved to a group would be lying about what it holds.</item>
/// </list>
///
/// <para>
/// THE ALLOWLIST IS CHECKED AGAINST THE REGISTRY'S CANONICAL KEY, not against the client's string:
/// <see cref="EntityReferenceValueTypeHandler.Validate"/> resolves the entity type first and passes the
/// resolved <see cref="EntityTypeItem"/> here, so casing games cannot slip a key past this check.
/// </para>
/// </summary>
public sealed class UserReferenceValueTypeHandler : EntityReferenceValueTypeHandler
{
    /// <summary>
    /// The code-owned target allowlist — see this class's own doc comment for why each excluded key is
    /// excluded. Ordinal comparison, because these keys are canonical registry identifiers that this
    /// handler compares against the registry's own resolved value, never against user input.
    /// </summary>
    public static readonly IReadOnlyList<string> AllowedTargetKeys = ["identity.user"];

    public UserReferenceValueTypeHandler(
        ILocalizer localizer,
        IEntityTypeRegistry entityTypes,
        IIdEncryptionService idEncryption,
        IEntityReadAuthorizer readAuthorizer)
        : base(localizer, entityTypes, idEncryption, readAuthorizer)
    {
    }

    public override CustomFieldValueType Type => CustomFieldValueType.UserReference;

    /// <summary>
    /// Identical to <see cref="EntityReferenceValueTypeHandler.Descriptor"/> except for the label key,
    /// and deliberately so. Both render through SCRIPE-Frontend's existing "server-select"
    /// <c>FieldConfig["type"]</c>: a user picker IS a server-backed searchable select, and there is no
    /// "user-select" member in that union to point at. Inventing one here would be the exact
    /// "declare a type nothing renders" trap the module's own Descriptor conventions warn against —
    /// so the two types differ in what the admin catalog CALLS them, and in what they will offer,
    /// not in the control that draws them.
    /// </summary>
    public override ValueTypeDescriptor Descriptor => new(
        LabelKey: "customField.valueTypes.userReference",
        BadgeVariant: "default",
        HasPlaceholder: true,
        HasOptions: false,
        FieldConfigType: "server-select");

    /// <inheritdoc />
    protected override bool IsAllowedTargetType(EntityTypeItem entityType) =>
        AllowedTargetKeys.Contains(entityType.Key, StringComparer.Ordinal);

    /// <inheritdoc />
    protected override string AllowedTargetTypeDescription => string.Join(", ", AllowedTargetKeys);
}
