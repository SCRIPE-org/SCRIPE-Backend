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
/// Abandon a field's unpublished Draft version.
///
/// <para>
/// WHY THIS EXISTS. <see cref="CreateFieldVersionDraftCommandHandler"/> allows exactly one draft per
/// definition and refuses a second with the message "A draft already exists for this field. Publish or
/// discard it first." There was no discard. So the first draft an admin created was permanent: it could
/// not be edited (nothing writes to a non-published version), and it blocked every future draft of that
/// field forever. The refusal named a remedy that did not exist, which is the worst shape a dead end
/// can take — it reads as an instruction.
/// </para>
///
/// <para>
/// DISCARD IS A STATUS TRANSITION, NOT A DELETE, and that is the whole design. Setting the draft to
/// <see cref="FieldVersionStatus.Archived"/> unblocks both of the places that look for a draft — the
/// one-draft check above and <see cref="PublishFieldVersionCommandHandler"/>'s
/// <c>FirstOrDefault(v =&gt; v.Status == Draft)</c> — without either handler needing to change, because
/// both match on Draft specifically.
/// </para>
///
/// <para>
/// A SOFT DELETE IS THE OBVIOUS FIRST INSTINCT AND IT BREAKS THE NEXT DRAFT. Not for the reason the
/// name suggests: <c>Repository.AsNoTrackingIgnoreFilters()</c>, which
/// <c>IFieldVersionRepository.GetByDefinitionIdsAsync</c> reads through, is
/// <c>DbSet.IgnoreQueryFilters().Where(e =&gt; !e.IsDeleted)</c> — it drops the TENANT filter and then
/// re-applies the soft-delete predicate by hand. So a soft-deleted draft is correctly hidden from the
/// one-draft check and from the publish handler's draft lookup, and both of those would behave.
/// </para>
///
/// <para>
/// What breaks is the version number. <see cref="CreateFieldVersionDraftCommandHandler"/> computes
/// <c>existing.Max(v =&gt; v.VersionNumber) + 1</c> over that same filtered read, so a soft-deleted v2
/// is invisible to the calculation — while the unique index on
/// <c>(FieldDefinitionId, VersionNumber)</c> still contains it, because that index carries no
/// <c>IsDeleted</c> filter. The next draft would therefore claim 2 again and fail the index on save. A
/// discard that makes the following create throw is not a discard.
/// </para>
///
/// <para>
/// A HARD DELETE WOULD HAVE WORKED, and was refused for two reasons. The draft's clone carried every
/// tenant's visibility rules forward, cross-tenant, so what was in a discarded draft is worth being
/// able to answer later. And version numbers are quoted in logs and in the audit trail: freeing v2 for
/// reuse would let two different schemas share the number, which makes those records ambiguous forever
/// in exchange for nothing.
/// </para>
///
/// <para>
/// Archiving avoids both. The row stays visible to the version-number calculation, so the next draft
/// mints a genuinely new number and a gap in the chain is the readable trace of a discard.
/// </para>
///
/// <para>
/// ARCHIVED RATHER THAN A NEW <c>Discarded</c> MEMBER. <see cref="FieldStatusTransitions"/> permits any
/// forward move (<c>to &gt;= from</c>), so Draft â†’ Archived is already legal, and the enum documents
/// Archived as "fully retired, hidden from every picker, historical-read only" — which is exactly an
/// abandoned draft. Adding a member would shift the numeric domain the column already stores and add a
/// second name for one state.
/// </para>
///
/// <para>
/// THE CHILD ROWS ARE DELIBERATELY LEFT IN PLACE. The cloned <c>FieldOption</c> and
/// <c>FieldVisibilityRule</c> rows keep pointing at the archived version. Nothing reads them:
/// <c>FieldVisibilityRuleLoader.ResolvePublishedVersionsAsync</c> filters to
/// <see cref="FieldVersionStatus.Published"/>, so an archived version's rules are never loaded and
/// never enforced. Leaving them costs nothing and is what makes the discarded draft answerable.
/// </para>
/// </summary>
public sealed record DiscardFieldVersionDraftCommand(string FieldId)
    : ICommand<DiscardFieldVersionDraftResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";

    /// <summary>
    /// Same prefix the create and publish handlers invalidate. Discarding changes which version a
    /// subsequent create clones from and which one a publish would find, both of which are cached
    /// reads.
    /// </summary>
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// What was discarded. <paramref name="VersionNumber"/> is reported because it is NOT reused — the next
/// draft mints a higher number — and a caller that assumed otherwise should be able to see that.
/// </summary>
public sealed record DiscardFieldVersionDraftResult(
    Guid DiscardedVersionId,
    int VersionNumber,
    int OptionsRetained,
    int RulesRetained
);

/// <summary>
/// Represents the DiscardFieldVersionDraftCommandHandler type.
/// </summary>
public sealed class DiscardFieldVersionDraftCommandHandler
    : IRequestHandler<DiscardFieldVersionDraftCommand, Result<DiscardFieldVersionDraftResult>>
{
    private readonly ICustomFieldRepository _fields;
    private readonly IFieldDefinitionRepository _definitions;
    private readonly IFieldVersionRepository _versions;
    private readonly IFieldOptionRepository _options;
    private readonly IFieldVisibilityRuleRepository _rules;
    private readonly ICustomFieldsUnitOfWork _uow;
    private readonly IIdEncryptionService _enc;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<DiscardFieldVersionDraftCommandHandler> _logger;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    public DiscardFieldVersionDraftCommandHandler(
        ICustomFieldRepository fields,
        IFieldDefinitionRepository definitions,
        IFieldVersionRepository versions,
        IFieldOptionRepository options,
        IFieldVisibilityRuleRepository rules,
        ICustomFieldsUnitOfWork uow,
        IIdEncryptionService enc,
        ICurrentUser currentUser,
        ILogger<DiscardFieldVersionDraftCommandHandler> logger,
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

    public async Task<Result<DiscardFieldVersionDraftResult>> Handle(
        DiscardFieldVersionDraftCommand request,
        CancellationToken ct
    )
    {
        // Super Admin, matching create and publish exactly. Discard is the third verb of one
        // cross-tenant lifecycle: a draft on a platform-owned field carries every tenant's rules, so
        // abandoning it is as cross-tenant an act as minting it was.
        if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Discarding a field version draft requires a Super Admin."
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
                "This field has no definition twin, so it has no version chain to discard from."
            );
        }

        var existing = await _versions.GetByDefinitionIdsAsync([twin.Id], ct);

        var draft = existing.FirstOrDefault(v => v.Status == FieldVersionStatus.Draft);
        if (draft is null)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "There is no draft version to discard for this field."
            );
        }

        // Counted before the transition purely so the response can report what is being kept rather
        // than removed. Cross-tenant on the rules side for the same reason the clone was: a
        // platform-owned field's draft holds rules belonging to tenants other than the caller, and a
        // tenant-filtered count here would under-report on exactly the fields where the number matters.
        var retainedOptions = await _options.GetByVersionIdsAsync([draft.Id], ct);
        using var rlsScope =
            field.TenantId is null
            && !_currentUser.TenantId.HasValue
            && (
                _currentUser.IsSystemProtectedAdmin
                || (_currentUser.IsSuperAdmin && _currentUser.ClaimTenantId is null)
            )
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "CustomFields.DiscardFieldVersionDraft.CountRules"
                )
                : null;
        var retainedRules = await _rules.GetByVersionIdsIgnoringTenantAsync([draft.Id], ct);

        // Asserted rather than assumed. FieldStatusTransitions permits any forward move, so this holds
        // today for Draft -> Archived; going through the table means a future narrowing of that rule
        // surfaces here as a refusal instead of as a silently illegal row.
        if (!FieldStatusTransitions.CanTransition(draft.Status, FieldVersionStatus.Archived))
        {
            return Error.Conflict(
                ErrorCodes.ValidationFailed,
                $"A version cannot move from {draft.Status} to Archived."
            );
        }

        draft.Status = FieldVersionStatus.Archived;
        _versions.Update(draft);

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

        // Warning, not information, and at the same level as a publish. This abandons work that
        // carried other tenants' rules forward, and it permanently consumes a version number.
        _logger.LogWarning(
            "Field {FieldId} discarded draft v{Version}; {Options} option(s) and {Rules} rule(s) "
                + "retained against the archived version. That version number will not be reused.",
            field.Id,
            draft.VersionNumber,
            retainedOptions.Count,
            retainedRules.Count
        );

        return Result.Success(
            new DiscardFieldVersionDraftResult(
                DiscardedVersionId: draft.Id,
                VersionNumber: draft.VersionNumber,
                OptionsRetained: retainedOptions.Count,
                RulesRetained: retainedRules.Count
            )
        );
    }
}
