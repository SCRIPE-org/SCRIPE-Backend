using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.FieldVersions;

/// <summary>
/// Promotes a <see cref="FieldVersionStatus.Draft"/> version to Published and deprecates the version it
/// supersedes (P-10), enforcing "exactly one Published per definition" and refusing publishes that
/// would drop visibility-rule coverage for any tenant.
/// </summary>
/// <param name="FieldId">The definition whose draft is being published.</param>
public sealed record PublishFieldVersionCommand(string FieldId)
    : ICommand<PublishFieldVersionResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";

    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>Outcome of publishing a draft field version.</summary>
/// <param name="PublishedVersionId">The version now live.</param>
/// <param name="VersionNumber">Its number.</param>
/// <param name="DeprecatedVersionId">The version it superseded, or null when there was none.</param>
/// <param name="RulesOnPublishedVersion">Visibility rule count on the newly published version.</param>
public sealed record PublishFieldVersionResult(
    Guid PublishedVersionId,
    int VersionNumber,
    Guid? DeprecatedVersionId,
    int RulesOnPublishedVersion
);

/// <summary>
/// Publishes a draft field version atomically in one save, serializing concurrent rule edits via
/// <c>FieldDefinition.ConcurrencyStamp</c> and refusing to publish drafts that drop rule coverage.
/// </summary>
public sealed class PublishFieldVersionCommandHandler
    : IRequestHandler<PublishFieldVersionCommand, Result<PublishFieldVersionResult>>
{
    private readonly ICustomFieldRepository _fields;
    private readonly IFieldDefinitionRepository _definitions;
    private readonly IFieldVersionRepository _versions;
    private readonly IFieldVisibilityRuleRepository _rules;
    private readonly ICustomFieldsUnitOfWork _uow;
    private readonly IIdEncryptionService _enc;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<PublishFieldVersionCommandHandler> _logger;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    public PublishFieldVersionCommandHandler(
        ICustomFieldRepository fields,
        IFieldDefinitionRepository definitions,
        IFieldVersionRepository versions,
        IFieldVisibilityRuleRepository rules,
        ICustomFieldsUnitOfWork uow,
        IIdEncryptionService enc,
        ICurrentUser currentUser,
        IDateTimeProvider clock,
        ILogger<PublishFieldVersionCommandHandler> logger,
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _fields = fields;
        _definitions = definitions;
        _versions = versions;
        _rules = rules;
        _uow = uow;
        _enc = enc;
        _currentUser = currentUser;
        _clock = clock;
        _logger = logger;
        _l = localizer;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result<PublishFieldVersionResult>> Handle(
        PublishFieldVersionCommand request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Publishing a field version requires a Super Admin."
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
            return Error.Conflict(ErrorCodes.NotFound, "This field has no definition twin.");
        }

        var all = await _versions.GetByDefinitionIdsAsync([twin.Id], ct);

        var draft = all.FirstOrDefault(v => v.Status == FieldVersionStatus.Draft);
        if (draft is null)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "There is no draft version to publish for this field."
            );
        }

        var incumbent = all.Where(v => v.Status == FieldVersionStatus.Published)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefault();

        // â”€â”€ The rule-enforcement backstop. Cross-tenant on BOTH sides, or the comparison is a lie. â”€â”€
        using var rlsScope =
            field.TenantId is null
            && !_currentUser.TenantId.HasValue
            && (
                _currentUser.IsSystemProtectedAdmin
                || (_currentUser.IsSuperAdmin && _currentUser.ClaimTenantId is null)
            )
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "CustomFields.PublishFieldVersion.CheckRules"
                )
                : null;
        var draftRules = await _rules.GetByVersionIdsIgnoringTenantAsync([draft.Id], ct);

        if (incumbent is not null)
        {
            var incumbentRules = await _rules.GetByVersionIdsIgnoringTenantAsync(
                [incumbent.Id],
                ct
            );

            var draftCountsByTenant = draftRules
                .GroupBy(r => r.TenantId)
                .ToDictionary(g => g.Key ?? Guid.Empty, g => g.Count());
            var lostRuleCount =
                incumbentRules.Count > 0 && draftRules.Count == 0
                || incumbentRules
                    .GroupBy(r => r.TenantId)
                    .Any(g =>
                        !draftCountsByTenant.TryGetValue(g.Key ?? Guid.Empty, out var draftCount)
                        || draftCount < g.Count()
                    );

            if (lostRuleCount)
            {
                _logger.LogError(
                    "Publish refused for field {FieldId}: v{Incumbent} carries {Count} visibility "
                        + "rule(s) and the draft v{Draft} carries only {DraftCount}. Publishing would "
                        + "disable or drop rule enforcement for this field.",
                    field.Id,
                    incumbent.VersionNumber,
                    incumbentRules.Count,
                    draft.VersionNumber,
                    draftRules.Count
                );

                return Error.Conflict(
                    ErrorCodes.ValidationFailed,
                    $"The current version has {incumbentRules.Count} visibility rule(s) that would "
                        + "not all be preserved by this draft. Create a fresh draft carrying every "
                        + "rule before publishing."
                );
            }

            if (
                !FieldStatusTransitions.CanTransition(
                    incumbent.Status,
                    FieldVersionStatus.Deprecated
                )
            )
            {
                return Error.Conflict(
                    ErrorCodes.ValidationFailed,
                    $"The current version cannot move from {incumbent.Status} to Deprecated."
                );
            }

            // Deprecated, not Archived: values captured under it stay valid and readable, and the
            // schema stays interpretable for them. Archived would hide it from every picker including
            // the historical reads that still need it.
            incumbent.Status = FieldVersionStatus.Deprecated;
            _versions.Update(incumbent);
        }

        if (!FieldStatusTransitions.CanTransition(draft.Status, FieldVersionStatus.Published))
        {
            return Error.Conflict(
                ErrorCodes.ValidationFailed,
                $"A version cannot move from {draft.Status} to Published."
            );
        }

        draft.Status = FieldVersionStatus.Published;
        draft.PublishedAtUtc = _clock.UtcNow;
        draft.PublishedBy = _currentUser.Id;
        _versions.Update(draft);

        // Both status writes land in one save, so there is never a moment with two Published versions
        // or none. A reader between two separate saves would see either duplicate live schemas or a
        // field with no schema at all.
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

        _logger.LogWarning(
            "Field {FieldId} published v{Version} carrying {Rules} visibility rule(s); "
                + "v{Previous} deprecated.",
            field.Id,
            draft.VersionNumber,
            draftRules.Count,
            incumbent?.VersionNumber.ToString() ?? "(none)"
        );

        return Result.Success(
            new PublishFieldVersionResult(
                PublishedVersionId: draft.Id,
                VersionNumber: draft.VersionNumber,
                DeprecatedVersionId: incumbent?.Id,
                RulesOnPublishedVersion: draftRules.Count
            )
        );
    }
}
