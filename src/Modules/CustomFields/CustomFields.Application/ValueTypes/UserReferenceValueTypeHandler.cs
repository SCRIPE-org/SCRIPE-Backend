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
/// EntityReference now has an OPTIONAL per-definition target pin
/// (<c>CustomField.ReferenceTargetEntityTypeKey</c>), and optional is as far as it can go: unpinned has
/// to stay legal for the fields that already exist, so a client still has to be able to name the target
/// type per value. UserReference has no such gap in either state -- its target set is statically known,
/// so a picker can be built against it with no definition-level configuration at all, which is what
/// <see cref="ImplicitTargetEntityTypeKey"/> below finally surfaces. A single handler covering both
/// would have to branch internally on which mode it was in, which is these two classes again, with
/// worse names and one shared mutable assumption.
///
/// <para>
/// AND THE PIN DOES NOT WEAKEN THE FIRST REASON ABOVE. The pin is checked AFTER
/// <see cref="IsAllowedTargetType"/>, never instead of it, so a UserReference definition still cannot
/// be pinned to <c>identity.theme</c>: <see cref="NormalizeTargetEntityTypeKey"/> runs the same
/// code-owned allowlist at configuration time that <see cref="EntityReferenceValueTypeHandler.Validate"/>
/// runs at value time. The security decision stays in code; the pin only ever NARROWS what code
/// already permits.
/// </para>
/// </para>
///
/// <para>
/// WHY THE ALLOWLIST IS EXACTLY ONE KEY. <c>identity.customer-account</c> has a NON-NULLABLE <c>TenantId</c>: every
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
///         a tenant-bound existence path for admins first, not a one-line addition here.
///         <para>
///         AND THAT PREREQUISITE IS STILL OPEN, despite what Wave 4.2 may look like from the outside.
///         <c>identity.admin</c> now HAS a record picker — <c>IdentityAdminLookupProvider</c> — and that
///         path is tenant-bound in exactly the way this exclusion asks for: the lookup registry
///         resolves <c>admins.view</c>'s effective scope and drops platform-owned rows for a tenant
///         caller, on the paged path and the by-id path alike. The gate this exclusion turns on is a
///         DIFFERENT one. <see cref="IEntityReadAuthorizer"/> resolves the target through
///         <see cref="IEntityExistenceRegistry"/> with <c>tenantId: null</c> and leans on the ambient EF
///         filter, which is <c>TenantId == null || TenantId == CurrentTenantId</c> — so it still admits
///         a platform-owned row to every tenant. Until that gate excludes platform rows the way the
///         lookup seam does, adding <c>identity.admin</c> here would let a caller who somehow holds a
///         platform admin's id WRITE a reference to it, even though no picker would have offered it and
///         the resolve endpoint would refuse to name it back. The existence of a picker is not the
///         prerequisite; a tenant-bound existence path is.
///         </para></item>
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
    public static readonly IReadOnlyList<string> AllowedTargetKeys = ["identity.customer-account"];

    public UserReferenceValueTypeHandler(
        ILocalizer localizer,
        IEntityTypeRegistry entityTypes,
        IIdEncryptionService idEncryption,
        IEntityReadAuthorizer readAuthorizer
    )
        : base(localizer, entityTypes, idEncryption, readAuthorizer) { }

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
    public override ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.userReference",
            BadgeVariant: "default",
            HasPlaceholder: true,
            HasOptions: false,
            FieldConfigType: "server-select"
        );

    /// <inheritdoc />
    protected override bool IsAllowedTargetType(EntityTypeItem entityType) =>
        AllowedTargetKeys.Contains(entityType.Key, StringComparer.Ordinal);

    /// <inheritdoc />
    protected override string AllowedTargetTypeDescription => string.Join(", ", AllowedTargetKeys);

    /// <summary>
    /// The target a picker gets for an UNPINNED UserReference field, and the reason this override
    /// exists at all: this class's own doc comment has always claimed "its target set is statically
    /// known, so a picker can be built against it today with no definition-level configuration" -- and
    /// until now nothing surfaced that fact to a client, so a picker had no way to act on it. Derived
    /// from <see cref="AllowedTargetKeys"/> rather than restating "identity.customer-account", so the two can never
    /// disagree; guarded on Count == 1 because with two allowed targets there is no single answer and
    /// the honest response becomes null again, exactly as on the base class.
    /// </summary>
    protected override string? ImplicitTargetEntityTypeKey =>
        AllowedTargetKeys.Count == 1 ? AllowedTargetKeys[0] : null;
}
