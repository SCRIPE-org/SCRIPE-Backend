using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using CustomFields.Domain.Entities;

namespace CustomFields.Application.FieldVersions;

/// <summary>
/// Mints a new <see cref="FieldVersion"/> in <see cref="FieldVersionStatus.Draft"/> by cloning the
/// definition's currently Published version — its scalars, its options, and its visibility rules (P-10).
///
/// <para>
/// Until this existed, versioning was declared in the schema and did not happen: exactly one place in
/// the module ever wrote a version's status (the bundle builder, stamping Published at creation), the
/// update path mutated that same row in place, and nothing ever produced a Draft.
/// </para>
/// </summary>
/// <param name="FieldId">The definition to mint a draft for.</param>
/// <summary>
/// Represents the CreateFieldVersionDraftCommand type.
/// </summary>
public sealed record CreateFieldVersionDraftCommand(string FieldId)
    : ICommand<FieldVersionDraftResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";

    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// What the draft carried across.
/// </summary>
/// <param name="DraftVersionId">The new draft.</param>
/// <param name="VersionNumber">Its version number, one past the highest that existed.</param>
/// <param name="OptionsCopied">How many <see cref="FieldOption"/> rows were cloned.</param>
/// <param name="RulesCopied">
/// How many <see cref="FieldVisibilityRule"/> rows were cloned. Reported prominently because a draft
/// that silently carried zero rules forward is the exact failure this command exists to prevent, and a
/// caller comparing this to the source count is the cheapest way to notice.
/// </param>
/// <param name="TenantsWithRules">
/// How many distinct tenants authored the rules that were copied. On a platform-owned field this is
/// expected to exceed one, and a value of one where the source had several means the tenant filter got
/// in the way.
/// </param>
/// <summary>
/// Represents the FieldVersionDraftResult type.
/// </summary>
public sealed record FieldVersionDraftResult(
    Guid DraftVersionId,
    int VersionNumber,
    int OptionsCopied,
    int RulesCopied,
    int TenantsWithRules
);
