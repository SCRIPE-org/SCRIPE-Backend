using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Commands;

/// <summary>
/// Create a new tenant-configurable custom field definition attached to a
/// registered entity-type key.
/// </summary>
public sealed record CreateCustomFieldCommand(
    string EntityTypeKey,
    string Key,
    string LabelEn,
    string? LabelAr,
    string? PlaceholderEn,
    string? PlaceholderAr,
    CustomFieldValueType ValueType,
    bool IsRequired,
    string? Options,
    int SortOrder,
    // Deprecated compatibility input. True requests Global only from trusted platform context.
    // False is safe for tenant callers, but platform context requires explicit Scope because false
    // cannot distinguish PlatformOnly from Global.
    bool? IsGlobal = null,
    // Wave 2 Step 2.5: which closed validator (if any) this Text field's
    // values are checked against, and its per-kind parameter. Appended at
    // the tail with a default so every pre-existing positional call site
    // keeps compiling unchanged (same convention IsGlobal established
    // above).
    ValidatorKind? ValidatorKind = null,
    string? ValidatorParam = null,
    // Wave 5 row 5.2: optional group assignment, encrypted FieldGroup id (null =
    // ungrouped). Appended at the tail with a default so every pre-existing
    // positional call site keeps compiling unchanged (same convention IsGlobal/
    // ValidatorKind established above). See CreateCustomFieldCommandHandler's own
    // comment for where this is persisted and why.
    string? FieldGroupId = null,
    // Wave 5 follow-up: Arabic labels for the same options, newline-separated and POSITIONALLY
    // ALIGNED with Options. Appended at the tail with a default, the same convention every other
    // additive parameter on this command uses, so no existing positional call site changes.
    string? OptionsAr = null,
    // Wave 6 ruling R10: the classification write path. Appended at the tail with defaults, same
    // convention every other additive parameter here uses. IsExportable defaults TRUE -- the twin
    // landing column was hardcoded false, so an exporter honouring it would have found no columns
    // at all, which is the defect R10 identified. Neither flag is a security boundary: field-level
    // security and the tenant scope are what keep a value the caller may not read out of an export.
    FieldSensitivity Sensitivity = FieldSensitivity.None,
    bool IsExportable = true,
    // Wave 4 follow-up: the per-definition reference target pin, validated against
    // IEntityTypeRegistry and the value type's own allowlist by the ONE shared gate
    // (ReferenceTargetOwnership.NormalizeTargetEntityType) both handlers call. Appended at the tail
    // with a default, the same convention every other additive parameter here uses. Null = unpinned,
    // which is legal and is what every pre-existing reference field is.
    string? ReferenceTargetEntityTypeKey = null,
    CustomFieldScope? Scope = null,
    string? OptionSetVersionId = null
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Update the display/behaviour metadata of an existing custom field.
/// The entity-type key and machine key are immutable once created.
/// Deliberately carries no ValueType -- the handler's validator gate must
/// read the persisted entity's ValueType, never a client-supplied one
/// (Wave 2 Step 2.5 Task 2; the edit form's hidden valueType field exists
/// only to drive the client's own isVisible logic).
/// </summary>
public sealed record UpdateCustomFieldCommand(
    string Id,
    string LabelEn,
    string? LabelAr,
    string? PlaceholderEn,
    string? PlaceholderAr,
    bool IsRequired,
    string? Options,
    int SortOrder,
    bool IsActive,
    // Wave 2 Step 2.5: appended at the tail with a default so every
    // pre-existing positional call site keeps compiling unchanged.
    ValidatorKind? ValidatorKind = null,
    string? ValidatorParam = null,
    // Wave 5 row 5.2: optional group re-assignment, encrypted FieldGroup id (null =
    // ungrouped). Same tail-append convention as Create's.
    string? FieldGroupId = null,
    // Wave 5 follow-up: Arabic labels for the same options, newline-separated and POSITIONALLY
    // ALIGNED with Options. Appended at the tail with a default, the same convention every other
    // additive parameter on this command uses, so no existing positional call site changes.
    string? OptionsAr = null,
    // Wave 6 ruling R10: the classification write path. Appended at the tail with defaults, same
    // convention every other additive parameter here uses. IsExportable defaults TRUE -- the twin
    // landing column was hardcoded false, so an exporter honouring it would have found no columns
    // at all, which is the defect R10 identified. Neither flag is a security boundary: field-level
    // security and the tenant scope are what keep a value the caller may not read out of an export.
    FieldSensitivity Sensitivity = FieldSensitivity.None,
    bool IsExportable = true,
    // Wave 4 follow-up: the per-definition reference target pin, validated against
    // IEntityTypeRegistry and the value type's own allowlist by the ONE shared gate
    // (ReferenceTargetOwnership.NormalizeTargetEntityType) both handlers call. Appended at the tail
    // with a default, the same convention every other additive parameter here uses. Null = unpinned,
    // which is legal and is what every pre-existing reference field is.
    string? ReferenceTargetEntityTypeKey = null,
    CustomFieldScope? Scope = null,
    bool? IsGlobal = null,
    byte[]? RowVersion = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Delete a custom field definition (soft delete).
/// </summary>
/// <param name="Id">The field's encrypted id.</param>
/// <param name="Force">
/// Proceed even though the definition still holds values (Wave 6 row 6.3).
///
/// <para>
/// Default false, and the refusal it enables is a deliberate behaviour change to an existing
/// endpoint. The delete is soft, but the retention job purges the values by database cascade once
/// the window passes — so an accidental delete of a field holding thousands of values is a delayed
/// data-loss event with no warning at the moment of the click. Refusing by default converts that
/// into a question.
/// </para>
///
/// <para>
/// A data-integrity confirmation, NOT a privilege check: it does not ask whether the caller is
/// allowed to destroy the data, only whether they know they are about to. Anyone who may delete the
/// field may also force it. Framing it as a privilege check would ship a guard nothing in this
/// codebase can currently prove, since no integration test exercises the authorization pipeline.
/// </para>
///
/// <para>
/// Trailing optional parameter, so every existing positional call site still compiles.
/// </para>
/// </param>
/// <summary>
/// Represents the DeleteCustomFieldCommand type.
/// </summary>
public sealed record DeleteCustomFieldCommand(string Id, bool Force = false)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}
