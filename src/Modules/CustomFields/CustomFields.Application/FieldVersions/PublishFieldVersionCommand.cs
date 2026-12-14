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
/// supersedes (P-10), enforcing the "exactly one Published per definition" invariant the schema declares
/// and nothing previously upheld.
/// </summary>
/// <param name="FieldId">The definition whose draft is being published.</param>
/// <summary>
/// Represents the PublishFieldVersionCommand type.
/// </summary>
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

/// <summary>
/// The outcome of a publish.
/// </summary>
/// <param name="PublishedVersionId">The version now live.</param>
/// <param name="VersionNumber">Its number.</param>
/// <param name="DeprecatedVersionId">The version it superseded, or null when there was none.</param>
/// <param name="RulesOnPublishedVersion">
/// How many visibility rules the newly published version carries.
///
/// <para>
/// Returned rather than merely logged because it is the number that says whether enforcement survived
/// the publish. A caller that sees rules on the outgoing version and zero here has just made every
/// conditionally hidden field visible, and this is the value that tells them so.
/// </para>
/// </param>
/// <summary>
/// Represents the PublishFieldVersionResult type.
/// </summary>
public sealed record PublishFieldVersionResult(
    Guid PublishedVersionId,
    int VersionNumber,
    Guid? DeprecatedVersionId,
    int RulesOnPublishedVersion
);

/// <summary>
/// Publishes the draft. Follows the shape of <c>PublishTenantPlanCommandHandler</c> in Entitlements —
/// demote the incumbent, promote the new one, one save — with one addition that module does not need.
///
/// <para>
/// <b>It refuses to publish a draft that would lose visibility-rule enforcement.</b> If the outgoing
/// published version carries rules and the draft carries none, publishing would turn every
/// conditionally hidden field unconditionally visible, silently, because zero rules evaluates to nothing
/// hidden. That is not a state a publish should be able to reach by accident, so it is refused with the
/// two counts named.
/// </para>
///
/// <para>
/// The check is a backstop rather than the primary defence: drafts are minted as complete clones by
/// <see cref="CreateFieldVersionDraftCommandHandler"/>, so a rule-less draft should be impossible. It
/// exists because "should be impossible" is exactly the class of assumption that stops being true, and
/// the failure it guards is invisible from the outside.
/// </para>
///
/// <para>
/// A deliberate consequence worth knowing: an admin who genuinely wants to remove every rule from a
/// field cannot do it through a publish. They delete the rules on the published version directly. That
/// is a narrower path, and it is the right one, because it is explicit about what it is doing.
/// </para>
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

            if (incumbentRules.Count > 0 && draftRules.Count == 0)
            {
                _logger.LogError(
                    "Publish refused for field {FieldId}: v{Incumbent} carries {Count} visibility "
                        + "rule(s) and the draft v{Draft} carries none. Publishing would disable rule "
                        + "enforcement for this field entirely.",
                    field.Id,
                    incumbent.VersionNumber,
                    incumbentRules.Count,
                    draft.VersionNumber
                );

                return Error.Conflict(
                    ErrorCodes.ValidationFailed,
                    $"The current version has {incumbentRules.Count} visibility rule(s) and the draft "
                        + "has none. Publishing would make every conditionally hidden field on this "
                        + "definition unconditionally visible. Copy the rules onto the draft, or delete "
                        + "them from the current version deliberately, before publishing."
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
        await _uow.SaveChangesAsync(ct);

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
