using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Handler for <see cref="GetOptionSetsQuery"/> (P-4).
///
/// <para>
/// Two queries total, never one per row: the sets, then every version of those sets in a single bulk
/// read, joined in process. The alternative -- a published-version lookup per set -- is the N+1 this
/// module's repository interfaces are explicitly documented to avoid.
/// </para>
/// </summary>
public sealed class GetOptionSetsQueryHandler
    : IRequestHandler<GetOptionSetsQuery, Result<IReadOnlyList<OptionSetResponse>>>
{
    private readonly IOptionSetRepository _sets;
    private readonly IOptionSetVersionRepository _versions;
    private readonly IIdEncryptionService _enc;

    public GetOptionSetsQueryHandler(
        IOptionSetRepository sets,
        IOptionSetVersionRepository versions,
        IIdEncryptionService idEncryption
    )
    {
        _sets = sets;
        _versions = versions;
        _enc = idEncryption;
    }

    public async Task<Result<IReadOnlyList<OptionSetResponse>>> Handle(
        GetOptionSetsQuery request,
        CancellationToken ct
    )
    {
        var sets = await _sets.GetAllVisibleAsync(ct);
        if (sets.Count == 0)
        {
            IReadOnlyList<OptionSetResponse> none = Array.Empty<OptionSetResponse>();
            return Result<IReadOnlyList<OptionSetResponse>>.Success(none);
        }

        var versions = await _versions.GetBySetIdsAsync(sets.Select(s => s.Id).ToList(), ct);
        var bySet = versions.GroupBy(v => v.OptionSetId).ToDictionary(g => g.Key, g => g.ToList());

        IReadOnlyList<OptionSetResponse> responses = sets.Select(s =>
                Project(s, bySet.GetValueOrDefault(s.Id))
            )
            .ToList();

        // Explicit Success<T>(...), not the bare-return implicit conversion: TValue is an interface
        // here, which makes the implicit Result<TValue>(TValue) operator ambiguous -- the same reason
        // GetFieldGroupsQueryHandler spells it out.
        return Result<IReadOnlyList<OptionSetResponse>>.Success(responses);
    }

    private OptionSetResponse Project(OptionSet set, List<OptionSetVersion>? versions)
    {
        // Highest version number wins if the "exactly one Published" invariant has somehow been
        // broken, so a list screen shows the newest live list rather than an arbitrary one.
        var published = versions
            ?.Where(v => v.Status == FieldVersionStatus.Published)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefault();

        return new OptionSetResponse(
            _enc.Encrypt(set.Id),
            set.StableKey,
            set.LabelEn,
            set.LabelAr,
            set.Description,
            set.IsSystemManaged,
            // DERIVED from TenantId, never read from a stored ownership column -- there is none, by
            // design.
            set.TenantId
                is null,
            versions?.Count ?? 0,
            published is null ? null : _enc.Encrypt(published.Id),
            published?.VersionNumber
        );
    }
}
