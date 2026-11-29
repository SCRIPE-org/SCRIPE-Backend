using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging;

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

/// <summary>
/// Clones the published version into a draft.
///
/// <para>
/// <b>CARRY-FORWARD HAPPENS HERE, NOT AT PUBLISH, AND THAT IS THE WHOLE DESIGN.</b> A draft begins life
/// as a complete copy, so by the time it is published there is nothing left to lose. The alternative —
/// publish a thin version and copy children across at that moment — makes the copy a step somebody can
/// omit, and omitting it is catastrophic in a specific and silent way:
/// </para>
///
/// <para>
/// A <see cref="FieldVisibilityRule"/> is stored against one concrete <c>FieldVersionId</c>. Rule
/// enforcement resolves the CURRENTLY published version and queries rules by that id, with no fallback
/// to the definition or to an earlier version. Zero rules loaded means zero rules evaluated, and zero
/// rules evaluated means <b>nothing hidden</b>. So publishing a version with no rules attached does not
/// fail — it silently turns every field an admin had configured to hide conditionally into one that is
/// unconditionally visible. Fields become visible that were deliberately hidden, with no error anywhere.
/// </para>
///
/// <para>
/// <b>And copying rules is not enough on its own.</b> A rule's <c>TenantId</c> is the tenant that
/// AUTHORED it, not the tenant owning the field, so a platform-owned field carries a separate rule set
/// per tenant. The read here is therefore explicitly cross-tenant, and each clone keeps its source
/// rule's own <c>TenantId</c> rather than taking the publisher's. A carry-forward that read through the
/// ambient tenant filter would copy only the publishing tenant's rules and drop every other tenant's,
/// failing open for all of them inside a handler that looked correct.
/// </para>
/// </summary>
public sealed class CreateFieldVersionDraftCommandHandler
    : IRequestHandler<CreateFieldVersionDraftCommand, Result<FieldVersionDraftResult>>
{
    private readonly ICustomFieldRepository _fields;
    private readonly IFieldDefinitionRepository _definitions;
    private readonly IFieldVersionRepository _versions;
    private readonly IFieldOptionRepository _options;
    private readonly IFieldVisibilityRuleRepository _rules;
    private readonly ICustomFieldsUnitOfWork _uow;
    private readonly IIdEncryptionService _enc;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<CreateFieldVersionDraftCommandHandler> _logger;
    private readonly ILocalizer _l;

    public CreateFieldVersionDraftCommandHandler(
        ICustomFieldRepository fields,
        IFieldDefinitionRepository definitions,
        IFieldVersionRepository versions,
        IFieldOptionRepository options,
        IFieldVisibilityRuleRepository rules,
        ICustomFieldsUnitOfWork uow,
        IIdEncryptionService enc,
        ICurrentUser currentUser,
        ILogger<CreateFieldVersionDraftCommandHandler> logger,
        ILocalizer localizer
    )
    {
        _fields = fields;
        _definitions = definitions;
        _versions = versions;
        _options = options;
        _rules = rules;
        _uow = uow;
        _enc = enc;
        _currentUser = currentUser;
        _logger = logger;
        _l = localizer;
    }

    public async Task<Result<FieldVersionDraftResult>> Handle(
        CreateFieldVersionDraftCommand request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Creating a field version draft requires a Super Admin."
            );
        }

        var fieldId = _enc.TryDecrypt(request.FieldId);
        if (fieldId is null || fieldId == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("custom field"));
        }

        var field = await _fields.GetByIdAsync(fieldId.Value, ct);
        if (field is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("custom field"));
        }

        var twins = await _definitions.FindAsync(
            d => d.EntityTypeKey == field.EntityTypeKey && d.StableKey == field.Key,
            ct
        );
        var twin = twins.FirstOrDefault();
        if (twin is null)
        {
            return Error.Conflict(
                ErrorCodes.NotFound,
                "This field has no definition twin, so it has no version chain to extend."
            );
        }

        var existing = await _versions.GetByDefinitionIdsAsync([twin.Id], ct);

        // One draft at a time. Two concurrent drafts of the same definition would both claim the next
        // version number and one would lose the unique index race, and more importantly an admin editing
        // "the draft" needs there to be exactly one.
        if (existing.Any(v => v.Status == FieldVersionStatus.Draft))
        {
            return Error.Conflict(
                ErrorCodes.HasDependentChildren,
                "A draft already exists for this field. Publish or discard it first."
            );
        }

        var source = existing
            .Where(v => v.Status == FieldVersionStatus.Published)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefault();

        if (source is null)
        {
            return Error.Conflict(
                ErrorCodes.NotFound,
                "This field has no published version to base a draft on."
            );
        }

        var draft = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = source.TenantId,
            FieldDefinitionId = twin.Id,
            // One past the HIGHEST that exists, not one past the published one. A deprecated v3 with a
            // published v2 would otherwise mint a second v3 and hit the (FieldDefinitionId,
            // VersionNumber) unique index.
            VersionNumber = existing.Max(v => v.VersionNumber) + 1,
            ValueType = source.ValueType,
            ConfigJson = source.ConfigJson,
            PlaceholderEn = source.PlaceholderEn,
            PlaceholderAr = source.PlaceholderAr,
            OptionSetVersionId = source.OptionSetVersionId,
            Status = FieldVersionStatus.Draft,
            EffectiveFromUtc = source.EffectiveFromUtc,
            EffectiveToUtc = source.EffectiveToUtc,
        };

        await _versions.AddAsync(draft, ct);

        // â”€â”€ Options. Already a cross-tenant read on this repository, so nothing special needed. â”€â”€
        var sourceOptions = await _options.GetByVersionIdsAsync([source.Id], ct);
        foreach (var option in sourceOptions)
        {
            await _options.AddAsync(
                new FieldOption
                {
                    Id = Guid.NewGuid(),
                    TenantId = option.TenantId,
                    FieldVersionId = draft.Id,
                    OptionSetItemId = option.OptionSetItemId,
                    Key = option.Key,
                    LabelEn = option.LabelEn,
                    LabelAr = option.LabelAr,
                    Color = option.Color,
                    IconKey = option.IconKey,
                    SortOrder = option.SortOrder,
                    Status = option.Status,
                },
                ct
            );
        }

        // â”€â”€ Visibility rules. CROSS-TENANT, and each clone keeps its SOURCE rule's tenant. â”€â”€
        var sourceRules = await _rules.GetByVersionIdsIgnoringTenantAsync([source.Id], ct);
        foreach (var rule in sourceRules)
        {
            await _rules.AddAsync(
                new FieldVisibilityRule
                {
                    Id = Guid.NewGuid(),
                    // The SOURCE rule's tenant, never _currentUser's. Taking the publisher's tenant would
                    // reassign every other tenant's rules to the publisher, which both loses their
                    // enforcement and applies their configuration to somebody else's records.
                    TenantId = rule.TenantId,
                    FieldVersionId = draft.Id,
                    RuleType = rule.RuleType,
                    ExpressionJson = rule.ExpressionJson,
                    Priority = rule.Priority,
                },
                ct
            );
        }

        await _uow.SaveChangesAsync(ct);

        var tenantsWithRules = sourceRules.Select(r => r.TenantId).Distinct().Count();

        _logger.LogInformation(
            "Draft v{Version} created for field {FieldId} from v{SourceVersion}: "
                + "{Options} options and {Rules} rules across {Tenants} tenant(s) carried forward.",
            draft.VersionNumber,
            field.Id,
            source.VersionNumber,
            sourceOptions.Count,
            sourceRules.Count,
            tenantsWithRules
        );

        return Result.Success(
            new FieldVersionDraftResult(
                DraftVersionId: draft.Id,
                VersionNumber: draft.VersionNumber,
                OptionsCopied: sourceOptions.Count,
                RulesCopied: sourceRules.Count,
                TenantsWithRules: tenantsWithRules
            )
        );
    }
}
