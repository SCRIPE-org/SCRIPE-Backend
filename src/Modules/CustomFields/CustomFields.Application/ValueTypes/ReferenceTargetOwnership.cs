using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 4 follow-up: the ONE registry-driven answer to "may this value type carry a per-definition
/// target entity type, and is this particular one legal" — sibling to
/// <see cref="SelectOptionsOwnership"/> and <see cref="ValidatorKindOwnership"/>, written the same way
/// and for the same reason: both <c>CreateCustomFieldCommandHandler</c> and
/// <c>UpdateCustomFieldCommandHandler</c> need this rule, and this module has twice shipped a bug
/// caused by the two of them keeping hand-copies of one rule that later diverged (see
/// SelectOptionsOwnership's own doc comment for the full history).
///
/// <para>
/// CAPABILITY-DRIVEN, NEVER AN ENUM COMPARISON. Ownership is
/// <c>handler is IEntityTargetedValueTypeHandler</c>, not
/// <c>type is EntityReference or UserReference</c> — the same correction ruling R9.5 made when it
/// replaced <c>handler is SelectValueTypeHandler</c> with <see cref="ValueTypeDescriptor.HasOptions"/>.
/// A hardcoded pair would have to be found and edited by hand the day a third targeted type ships, and
/// the failure mode is silent: the new type's definitions would simply refuse every target key with
/// "this value type cannot carry a target", before its own handler ever ran.
/// </para>
///
/// <para>
/// DEGRADES, NEVER THROWS, for a value type with no registered handler at all — same posture every
/// other <c>TryGet</c> call site in this module takes. A definition whose stored ValueType has lost its
/// handler reports no target rather than failing the request; a SUBMITTED target key for such a type is
/// still refused, because accepting configuration nothing can enforce is the worse of the two.
/// </para>
/// </summary>
public static class ReferenceTargetOwnership
{
    /// <summary>
    /// True for any value type whose handler declares the
    /// <see cref="IEntityTargetedValueTypeHandler"/> capability — i.e. one that may legally be pinned
    /// to a target entity type. False (never throws) for a type with no registered handler.
    /// </summary>
    public static bool OwnsTargetEntityType(
        this IValueTypeHandlerRegistry registry,
        CustomFieldValueType type
    ) => registry.TryGet(type, out var handler) && handler is IEntityTargetedValueTypeHandler;

    /// <summary>
    /// The ONE shared definition-time gate, called by both the create and the update handler. Returns
    /// the value to PERSIST on success — the registry's canonical key, or null for "unpinned" — and a
    /// validation <see cref="Error"/> otherwise; callers convert via <see cref="Result{TValue}"/>'s
    /// implicit operator from Error.
    ///
    /// <para>
    /// TWO REFUSALS LIVE IN DIFFERENT PLACES, deliberately. "This value type targets nothing, so a
    /// target key is meaningless on it" is decided HERE, because it is a fact about the type rather
    /// than about the key, and a type with no handler cannot be asked. Everything about the key itself
    /// — is it registered, is it an allowed target for THIS type, what is its canonical casing — is the
    /// handler's, because only the handler owns the allowlist. Same split
    /// <see cref="SelectOptionsOwnership.ValidateOptionsOwnership"/> uses for options.
    /// </para>
    ///
    /// <para>
    /// ASYMMETRIC WITH OPTIONS ON ONE POINT, and it matters: options are REQUIRED for a type that owns
    /// them, a target pin is not. A targeted type with no pin is a reference field that accepts any of
    /// its allowed target types, which is every reference field that existed before this gate did.
    /// There is therefore no "targetRequired" refusal here to mirror
    /// <c>customFields.optionsRequired</c>.
    /// </para>
    /// </summary>
    public static Result<string?> NormalizeTargetEntityType(
        this IValueTypeHandlerRegistry registry,
        CustomFieldValueType valueType,
        string? submittedTargetEntityTypeKey,
        ILocalizer l
    )
    {
        if (
            registry.TryGet(valueType, out var handler)
            && handler is IEntityTargetedValueTypeHandler targeted
        )
        {
            return targeted.NormalizeTargetEntityTypeKey(submittedTargetEntityTypeKey);
        }

        // IsNullOrWhiteSpace, never == null: Oracle coerces an empty-string write to NULL, so a check
        // recognizing only the literal null form holds on PostgreSql/SqlServer and silently diverges on
        // Oracle after a round trip -- the same R1 reasoning ValidatorKindOwnership records.
        return string.IsNullOrWhiteSpace(submittedTargetEntityTypeKey)
            ? Result.Success<string?>(null)
            : Error.Validation(
                ErrorCodes.InvalidFormat,
                l["customFields.referenceTargetNotAllowed", new { valueType }]
            );
    }

    /// <summary>
    /// READ side: the entity-type key a picker should offer for a field with this stored
    /// configuration, or null when there is nothing to offer. Null for every non-targeted value type,
    /// so a caller can pass every definition through this without branching on ValueType first.
    /// </summary>
    public static string? ResolveTargetEntityType(
        this IValueTypeHandlerRegistry registry,
        CustomFieldValueType valueType,
        string? configuredTargetEntityTypeKey
    ) =>
        registry.TryGet(valueType, out var handler)
        && handler is IEntityTargetedValueTypeHandler targeted
            ? targeted.ResolveTargetEntityTypeKey(configuredTargetEntityTypeKey)
            : null;
}
