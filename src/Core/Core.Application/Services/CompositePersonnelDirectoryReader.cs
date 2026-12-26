using System.Collections.ObjectModel;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Common;
using Core.Application.Localization;

namespace Core.Application.Services;

/// <summary>
/// Selects the authoritative <see cref="IPersonnelDirectorySource"/> per tenant:
/// uses <see cref="PersonnelSource.Hrms"/> when deployed and enabled (<c>Hrms.Enabled</c>),
/// otherwise falls back to <see cref="PersonnelSource.Contacts"/>, failing closed when no
/// eligible source is available.
/// </summary>
public sealed class CompositePersonnelDirectoryReader : IPersonnelDirectoryReader
{
    private const int MinPageSize = 1;
    private const int MaxPageSize = 50;

    private readonly IReadOnlyList<IPersonnelDirectorySource> _sources;
    private readonly IFeatureChecker _featureChecker;

    public CompositePersonnelDirectoryReader(
        IEnumerable<IPersonnelDirectorySource> sources,
        IFeatureChecker featureChecker
    )
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(featureChecker);

        _sources = sources.ToArray();
        _featureChecker = featureChecker;
    }

    public async Task<Result<PersonnelSummary>> GetByIdAsync(
        Guid tenantId,
        Guid personnelId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || personnelId == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Personnel record not found.");
        }

        var source = await ResolveSourceAsync(tenantId, ct);
        if (source is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Personnel record not found.");
        }

        return await source.GetByIdAsync(tenantId, personnelId, ct);
    }

    public async Task<IReadOnlyDictionary<Guid, PersonnelSummary>> GetByIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> personnelIds,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || personnelIds is null || personnelIds.Count == 0)
        {
            return ReadOnlyDictionary<Guid, PersonnelSummary>.Empty;
        }

        var source = await ResolveSourceAsync(tenantId, ct);
        if (source is null)
        {
            return ReadOnlyDictionary<Guid, PersonnelSummary>.Empty;
        }

        return await source.GetByIdsAsync(tenantId, personnelIds, ct);
    }

    public async Task<
        IReadOnlyDictionary<Guid, IReadOnlySet<Guid>>
    > GetActiveBranchIdsByPersonnelAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> personnelIds,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || personnelIds.Count == 0)
            return ReadOnlyDictionary<Guid, IReadOnlySet<Guid>>.Empty;
        var source = await ResolveSourceAsync(tenantId, ct);
        return source is null
            ? ReadOnlyDictionary<Guid, IReadOnlySet<Guid>>.Empty
            : await source.GetActiveBranchIdsByPersonnelAsync(tenantId, personnelIds, ct);
    }

    public async Task<Guid?> GetActivePersonnelIdForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || identityUserId == Guid.Empty)
        {
            return null;
        }

        var source = await ResolveSourceAsync(tenantId, ct);
        if (source is null)
        {
            return null;
        }

        return await source.GetActivePersonnelIdForUserAsync(tenantId, identityUserId, ct);
    }

    public async Task<IReadOnlyCollection<Guid>> GetAssignedOrganizationUnitIdsForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || identityUserId == Guid.Empty)
        {
            return Array.Empty<Guid>();
        }

        var source = await ResolveSourceAsync(tenantId, ct);
        if (source is null)
        {
            return Array.Empty<Guid>();
        }

        return await source.GetAssignedOrganizationUnitIdsForUserAsync(
            tenantId,
            identityUserId,
            ct
        );
    }

    public async Task<IReadOnlyList<PersonnelSummary>> SearchActiveAsync(
        Guid tenantId,
        string? search = null,
        Guid? branchId = null,
        int pageSize = 20,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty)
        {
            return Array.Empty<PersonnelSummary>();
        }

        var source = await ResolveSourceAsync(tenantId, ct);
        if (source is null)
        {
            return Array.Empty<PersonnelSummary>();
        }

        var boundedPageSize = Math.Clamp(pageSize, MinPageSize, MaxPageSize);
        return await source.SearchActiveAsync(tenantId, search, branchId, boundedPageSize, ct);
    }

    private async Task<IPersonnelDirectorySource?> ResolveSourceAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        var hrms = _sources.FirstOrDefault(s => s.Source == PersonnelSource.Hrms);
        if (hrms is not null)
        {
            var flag = string.IsNullOrWhiteSpace(hrms.RequiredFeatureFlag)
                ? "Hrms.Enabled"
                : hrms.RequiredFeatureFlag;
            if (await _featureChecker.IsEnabledAsync(tenantId, flag, ct))
            {
                return hrms;
            }
        }

        var contactsSource = _sources.FirstOrDefault(s => s.Source == PersonnelSource.Contacts);
        if (contactsSource is not null)
        {
            if (
                string.IsNullOrWhiteSpace(contactsSource.RequiredFeatureFlag)
                || await _featureChecker.IsEnabledAsync(
                    tenantId,
                    contactsSource.RequiredFeatureFlag,
                    ct
                )
            )
            {
                return contactsSource;
            }
        }

        return null;
    }
}
