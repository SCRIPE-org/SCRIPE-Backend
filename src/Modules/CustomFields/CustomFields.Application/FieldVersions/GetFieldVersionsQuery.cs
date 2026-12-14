using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.FieldVersions;

/// <summary>
/// The version chain of one custom field, newest first.
///
/// <para>
/// WHY THIS EXISTS. The version lifecycle was write-only. An admin could mint a draft and publish it,
/// but nothing could report that a draft existed, what number it held, or what it carried — so the
/// refusal "a draft already exists for this field" named a resource the product could not show.
/// <c>FieldVersionsController</c>'s own comment records the consequence: it returns 200 rather than 201
/// for a created draft precisely because "no GET route for a field version exists anywhere in this
/// module", which would have left a 201's Location header pointing at nothing.
/// </para>
///
/// <para>
/// EVERY STATUS, INCLUDING ARCHIVED. A caller needs the Deprecated versions to interpret historical
/// values captured under them, and the Archived ones because that is what a discarded draft becomes —
/// filtering them out would make a discard look like the draft had never been created, and make the
/// gap in version numbers unexplainable.
/// </para>
///
/// <para>
/// SOFT-DELETED ROWS ARE NOT RETURNED, and that is the repository's doing rather than this handler's.
/// <c>GetByDefinitionIdsAsync</c> reads through <c>AsNoTrackingIgnoreFilters()</c>, which despite its
/// name is <c>DbSet.IgnoreQueryFilters().Where(e =&gt; !e.IsDeleted)</c> — it drops the tenant filter
/// and re-applies the soft-delete predicate. So the chain can have a hole in its numbering that this
/// endpoint cannot explain. In practice a discarded draft is Archived rather than deleted precisely so
/// that it stays visible here, and nothing in this module soft-deletes a version, so the case is
/// currently unreachable. It is documented rather than guarded because the honest answer is that the
/// read cannot see those rows, not that they do not matter.
/// </para>
///
/// <para>
/// WHAT A ROW MAY NOT CARRY. Not <c>ConfigJson</c>. It is a per-type configuration blob, unbounded, and
/// this is a list endpoint — returning it would make the payload grow with the number of versions for
/// no purpose a chain view has. Not <c>CorrelationId</c> or <c>ConcurrencyStamp</c> either: both are
/// internal machinery, and the stamp is the token an optimistic-concurrency write compares, so putting
/// it on a read a tenant admin can reach would hand out the means to win a race deliberately.
/// </para>
/// </summary>
public sealed record GetFieldVersionsQuery(string FieldId)
    : IQuery<Result<FieldVersionsResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "CustomFields.Enabled";
}

/// <summary>
/// One version in the chain. Ids are encrypted, like every other id this product puts on the wire.
/// </summary>
/// <param name="Id">Encrypted <c>FieldVersion.Id</c>.</param>
/// <param name="VersionNumber">1-based and never reused, so a gap means a version was discarded.</param>
/// <param name="Status">Draft, Published, Deprecated or Archived.</param>
/// <param name="OptionCount">
/// How many options this version owns. Present so a caller can compare a draft against the version it
/// was cloned from — a draft that carried fewer forward is the failure the clone design exists to
/// prevent.
/// </param>
/// <param name="RuleCount">
/// Visibility rules on this version, counted ACROSS ALL TENANTS. This is the number
/// <c>PublishFieldVersionCommandHandler</c> compares to decide whether to refuse a publish, so it must
/// be counted the same way the handler counts it or the caller cannot predict the refusal.
/// </param>
/// <param name="IsPlatformOwned">
/// True when the version has no tenant. Reported as a flag rather than as the tenant id: a caller needs
/// to know a version is shared, and does not need another tenant's identifier to learn it.
/// </param>
/// <param name="BoundOptionSetVersionId">
/// Encrypted <c>FieldVersion.OptionSetVersionId</c>, or null when this version has no option set
/// attached. Added so a caller can answer "is this version currently bound, and to what" without
/// guessing -- before this field existed, the option-set binding UI had to offer Bind and Rebind as two
/// blind buttons and let a 409 tell the admin which one applied. The id alone is enough for a caller
/// that already has the option-set list loaded (it carries each set's own published version id) to
/// resolve a display name locally, without a second round trip.
/// </param>
/// <summary>
/// Represents the FieldVersionSummary type.
/// </summary>
public sealed record FieldVersionSummary(
    string Id,
    int VersionNumber,
    FieldVersionStatus Status,
    int OptionCount,
    int RuleCount,
    bool IsPlatformOwned,
    DateTime? EffectiveFromUtc,
    DateTime? EffectiveToUtc,
    DateTime? PublishedAtUtc,
    string? BoundOptionSetVersionId
);

/// <summary>
/// The chain plus the two facts a caller would otherwise have to derive by scanning it — which is the
/// scan the create and publish handlers each perform, so answering it here keeps the client's model of
/// "can I create a draft" and "can I publish" aligned with the handlers' own.
/// </summary>
public sealed record FieldVersionsResponse(
    string FieldId,
    IReadOnlyList<FieldVersionSummary> Versions,
    bool HasDraft,
    int? PublishedVersionNumber
);

/// <summary>
/// Represents the GetFieldVersionsQueryHandler type.
/// </summary>
public sealed class GetFieldVersionsQueryHandler
    : IRequestHandler<GetFieldVersionsQuery, Result<FieldVersionsResponse>>
{
    private readonly ICustomFieldRepository _fields;
    private readonly IFieldDefinitionRepository _definitions;
    private readonly IFieldVersionRepository _versions;
    private readonly IFieldOptionRepository _options;
    private readonly IFieldVisibilityRuleRepository _rules;
    private readonly IIdEncryptionService _enc;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    public GetFieldVersionsQueryHandler(
        ICustomFieldRepository fields,
        IFieldDefinitionRepository definitions,
        IFieldVersionRepository versions,
        IFieldOptionRepository options,
        IFieldVisibilityRuleRepository rules,
        IIdEncryptionService enc,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _fields = fields;
        _definitions = definitions;
        _versions = versions;
        _options = options;
        _rules = rules;
        _enc = enc;
        _currentUser = currentUser;
        _l = localizer;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result<FieldVersionsResponse>> Handle(
        GetFieldVersionsQuery request,
        CancellationToken ct
    )
    {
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

        // The tenant fence. GetByIdAsync above carries the ambient filter, which admits a platform-owned
        // field (TenantId == null) to every tenant -- correct here, and deliberate: a field DEFINITION
        // is shared configuration, the same reading under which a tenant may read the platform's ISO
        // option sets. What is refused is another TENANT's field, which the ambient filter already stops,
        // and this check makes explicit rather than leaving to it.
        if (_currentUser.TenantId.HasValue)
        {
            if (field.TenantId is not null && field.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("custom field"));
            }
        }
        else if (!_currentUser.IsSuperAdmin)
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
            // Not a 404 and not an error: a field with no definition twin has no version chain, which is
            // an empty chain rather than a missing resource. The create handler refuses with a conflict
            // on the same condition because it is being asked to extend a chain; a reader is not.
            return Result.Success(
                new FieldVersionsResponse(
                    FieldId: request.FieldId,
                    Versions: [],
                    HasDraft: false,
                    PublishedVersionNumber: null
                )
            );
        }

        var versions = await _versions.GetByDefinitionIdsAsync([twin.Id], ct);
        if (versions.Count == 0)
        {
            return Result.Success(
                new FieldVersionsResponse(
                    FieldId: request.FieldId,
                    Versions: [],
                    HasDraft: false,
                    PublishedVersionNumber: null
                )
            );
        }

        var versionIds = versions.Select(v => v.Id).ToList();

        // Both counts in one call each, then grouped in memory -- never one call per version. This is
        // the same bulk-load discipline IFieldVersionRepository's own doc comment insists on for the
        // value save path, and a chain is unbounded in length.
        var options = await _options.GetByVersionIdsAsync(versionIds, ct);
        using var rlsScope =
            field.TenantId is null
            && !_currentUser.TenantId.HasValue
            && (
                _currentUser.IsSystemProtectedAdmin
                || (_currentUser.IsSuperAdmin && _currentUser.ClaimTenantId is null)
            )
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "CustomFields.GetFieldVersions.CountRules"
                )
                : null;
        var rules = await _rules.GetByVersionIdsIgnoringTenantAsync(versionIds, ct);

        var optionCounts = options
            .GroupBy(o => o.FieldVersionId)
            .ToDictionary(g => g.Key, g => g.Count());
        var ruleCounts = rules
            .GroupBy(r => r.FieldVersionId)
            .ToDictionary(g => g.Key, g => g.Count());

        var summaries = versions
            // Newest first. Descending by number rather than by a date, because VersionNumber is the
            // ordering the whole chain is defined by and PublishedAtUtc is null on a draft.
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => new FieldVersionSummary(
                Id: _enc.Encrypt(v.Id),
                VersionNumber: v.VersionNumber,
                Status: v.Status,
                OptionCount: optionCounts.GetValueOrDefault(v.Id),
                RuleCount: ruleCounts.GetValueOrDefault(v.Id),
                IsPlatformOwned: v.TenantId is null,
                EffectiveFromUtc: v.EffectiveFromUtc,
                EffectiveToUtc: v.EffectiveToUtc,
                PublishedAtUtc: v.PublishedAtUtc,
                BoundOptionSetVersionId: v.OptionSetVersionId.HasValue
                    ? _enc.Encrypt(v.OptionSetVersionId.Value)
                    : null
            ))
            .ToList();

        // Computed from the same predicates the handlers use, not from the projected list, so these two
        // fields cannot drift from what a create or publish call will actually decide.
        var hasDraft = versions.Any(v => v.Status == FieldVersionStatus.Draft);
        var published = versions
            .Where(v => v.Status == FieldVersionStatus.Published)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefault();

        return Result.Success(
            new FieldVersionsResponse(
                FieldId: request.FieldId,
                Versions: summaries,
                HasDraft: hasDraft,
                PublishedVersionNumber: published?.VersionNumber
            )
        );
    }
}
