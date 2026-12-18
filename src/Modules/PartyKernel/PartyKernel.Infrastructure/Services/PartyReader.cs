using System.Collections.ObjectModel;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Default <see cref="IPartyReader"/>: delegates to <see cref="IPartyRepository"/>,
/// which is already tenant-filtered at the DbContext level. The explicit
/// <c>party.TenantId != tenantId</c> check below is defense in depth — the loaded row's
/// tenant is verified rather than trusted as the only authorization, so a caller-supplied
/// <paramref name="tenantId"/>/<c>partyId</c> mismatch can never appear valid even if the
/// ambient query filter were ever bypassed.
/// </summary>
public sealed class PartyReader : IPartyReader
{
    private readonly IPartyRepository _repository;

    public PartyReader(IPartyRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<PartySummary>> GetByIdAsync(
        Guid tenantId,
        Guid partyId,
        CancellationToken ct = default
    )
    {
        var party = await _repository.GetByIdAsync(partyId, ct);

        // Identical outcome for "does not exist" and "exists in a different tenant" —
        // never let a foreign reference be distinguishable from an absent one.
        if (party is null || party.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, "The referenced party was not found.");
        }

        return new PartySummary(party.Id, tenantId, party.DisplayName);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesByIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || partyIds is null || partyIds.Count == 0)
        {
            return ReadOnlyDictionary<Guid, string>.Empty;
        }

        var distinctIds = partyIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (distinctIds.Length == 0)
        {
            return ReadOnlyDictionary<Guid, string>.Empty;
        }

        var result = new Dictionary<Guid, string>(distinctIds.Length);
        foreach (var batch in distinctIds.Chunk(500))
        {
            var rows = await _repository
                .AsNoTracking()
                .Where(party =>
                    party.TenantId == tenantId && !party.IsDeleted && batch.Contains(party.Id)
                )
                .Select(party => new { party.Id, party.DisplayName })
                .ToListAsync(ct);

            foreach (var row in rows)
            {
                if (!string.IsNullOrWhiteSpace(row.DisplayName))
                {
                    result[row.Id] = row.DisplayName;
                }
            }
        }

        return result.Count == 0 ? ReadOnlyDictionary<Guid, string>.Empty : result;
    }
}
