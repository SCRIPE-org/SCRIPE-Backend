using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.FieldVersions;

/// <summary>
/// Clones the published version into a draft.
///
/// <para>
/// <b>CARRY-FORWARD HAPPENS HERE, NOT AT PUBLISH, AND THAT IS THE WHOLE DESIGN.</b> A draft begins life
/// as a complete copy, so by the time it is published there is nothing left to lose. The alternative —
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
    private readonly IRlsElevationScope? _rlsElevation;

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
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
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
        _rlsElevation = rlsElevation;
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

        // Options are already read cross-tenant on the repository.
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

        // Visibility rules. CROSS-TENANT, and each clone keeps its SOURCE rule's tenant.
        using var rlsScope =
            field.TenantId is null
            && !_currentUser.TenantId.HasValue
            && (
                _currentUser.IsSystemProtectedAdmin
                || (_currentUser.IsSuperAdmin && _currentUser.ClaimTenantId is null)
            )
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "CustomFields.CreateFieldVersionDraft.CloneRules"
                )
                : null;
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

        _definitions.AdvanceConcurrencyStamp(twin);
        try
        {
            await _uow.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (_uow.IsConcurrencyConflict(ex))
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                "The field definition was modified concurrently; retry your request."
            );
        }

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
