using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Persistence.Repositories;

/// <summary>
/// Party repository implementation
/// </summary>
public class PartyRepository : Repository<Party, Guid>, IPartyRepository
{
    private readonly PartyKernelDbContext _dbContext;

    public PartyRepository(PartyKernelDbContext context)
        : base(context)
    {
        _dbContext = context;
    }

    public Task<(IReadOnlyList<Party> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, null, null, true, ct);

    public Task<(IReadOnlyList<Party> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        PartyType? typeFilter,
        string? sortBy,
        bool searchContactPoints = true,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, typeFilter, sortBy, searchContactPoints, true, ct);

    public async Task<(IReadOnlyList<Party> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        PartyType? typeFilter,
        string? sortBy,
        bool searchContactPoints,
        bool searchTaxId,
        CancellationToken ct = default
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<Party>());

        if (typeFilter.HasValue)
        {
            var tf = typeFilter.Value;
            query = query.Where(p => p.Type == tf);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var rawTerm = search.Trim();
            var term = rawTerm.ToLowerInvariant();
            if (searchContactPoints && searchTaxId)
            {
                query = query.Where(p =>
                    p.DisplayName.Contains(rawTerm)
                    || p.DisplayName.ToLower().Contains(term)
                    || _dbContext.PartyPeople.Any(pp =>
                        !pp.IsDeleted
                        && pp.PartyId == p.Id
                        && (
                            (
                                pp.FullName != null
                                && (
                                    pp.FullName.Contains(rawTerm)
                                    || pp.FullName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.GivenName != null
                                && (
                                    pp.GivenName.Contains(rawTerm)
                                    || pp.GivenName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.MiddleNames != null
                                && (
                                    pp.MiddleNames.Contains(rawTerm)
                                    || pp.MiddleNames.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.FamilyName != null
                                && (
                                    pp.FamilyName.Contains(rawTerm)
                                    || pp.FamilyName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.FirstName != null
                                && (
                                    pp.FirstName.Contains(rawTerm)
                                    || pp.FirstName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.LastName != null
                                && (
                                    pp.LastName.Contains(rawTerm)
                                    || pp.LastName.ToLower().Contains(term)
                                )
                            )
                        )
                    )
                    || _dbContext.PartyOrganizations.Any(po =>
                        !po.IsDeleted
                        && po.PartyId == p.Id
                        && (
                            po.LegalName.Contains(rawTerm)
                            || po.LegalName.ToLower().Contains(term)
                            || (
                                po.TaxId != null
                                && (po.TaxId.Contains(rawTerm) || po.TaxId.ToLower().Contains(term))
                            )
                        )
                    )
                    || _dbContext.ContactPoints.Any(cp =>
                        !cp.IsDeleted
                        && cp.PartyId == p.Id
                        && (cp.Value.Contains(rawTerm) || cp.Value.ToLower().Contains(term))
                    )
                );
            }
            else if (searchContactPoints)
            {
                query = query.Where(p =>
                    p.DisplayName.Contains(rawTerm)
                    || p.DisplayName.ToLower().Contains(term)
                    || _dbContext.PartyPeople.Any(pp =>
                        !pp.IsDeleted
                        && pp.PartyId == p.Id
                        && (
                            (
                                pp.FullName != null
                                && (
                                    pp.FullName.Contains(rawTerm)
                                    || pp.FullName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.GivenName != null
                                && (
                                    pp.GivenName.Contains(rawTerm)
                                    || pp.GivenName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.MiddleNames != null
                                && (
                                    pp.MiddleNames.Contains(rawTerm)
                                    || pp.MiddleNames.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.FamilyName != null
                                && (
                                    pp.FamilyName.Contains(rawTerm)
                                    || pp.FamilyName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.FirstName != null
                                && (
                                    pp.FirstName.Contains(rawTerm)
                                    || pp.FirstName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.LastName != null
                                && (
                                    pp.LastName.Contains(rawTerm)
                                    || pp.LastName.ToLower().Contains(term)
                                )
                            )
                        )
                    )
                    || _dbContext.PartyOrganizations.Any(po =>
                        !po.IsDeleted
                        && po.PartyId == p.Id
                        && (po.LegalName.Contains(rawTerm) || po.LegalName.ToLower().Contains(term))
                    )
                    || _dbContext.ContactPoints.Any(cp =>
                        !cp.IsDeleted
                        && cp.PartyId == p.Id
                        && (cp.Value.Contains(rawTerm) || cp.Value.ToLower().Contains(term))
                    )
                );
            }
            else if (searchTaxId)
            {
                query = query.Where(p =>
                    p.DisplayName.Contains(rawTerm)
                    || p.DisplayName.ToLower().Contains(term)
                    || _dbContext.PartyPeople.Any(pp =>
                        !pp.IsDeleted
                        && pp.PartyId == p.Id
                        && (
                            (
                                pp.FullName != null
                                && (
                                    pp.FullName.Contains(rawTerm)
                                    || pp.FullName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.GivenName != null
                                && (
                                    pp.GivenName.Contains(rawTerm)
                                    || pp.GivenName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.MiddleNames != null
                                && (
                                    pp.MiddleNames.Contains(rawTerm)
                                    || pp.MiddleNames.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.FamilyName != null
                                && (
                                    pp.FamilyName.Contains(rawTerm)
                                    || pp.FamilyName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.FirstName != null
                                && (
                                    pp.FirstName.Contains(rawTerm)
                                    || pp.FirstName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.LastName != null
                                && (
                                    pp.LastName.Contains(rawTerm)
                                    || pp.LastName.ToLower().Contains(term)
                                )
                            )
                        )
                    )
                    || _dbContext.PartyOrganizations.Any(po =>
                        !po.IsDeleted
                        && po.PartyId == p.Id
                        && (
                            po.LegalName.Contains(rawTerm)
                            || po.LegalName.ToLower().Contains(term)
                            || (
                                po.TaxId != null
                                && (po.TaxId.Contains(rawTerm) || po.TaxId.ToLower().Contains(term))
                            )
                        )
                    )
                );
            }
            else
            {
                query = query.Where(p =>
                    p.DisplayName.Contains(rawTerm)
                    || p.DisplayName.ToLower().Contains(term)
                    || _dbContext.PartyPeople.Any(pp =>
                        !pp.IsDeleted
                        && pp.PartyId == p.Id
                        && (
                            (
                                pp.FullName != null
                                && (
                                    pp.FullName.Contains(rawTerm)
                                    || pp.FullName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.GivenName != null
                                && (
                                    pp.GivenName.Contains(rawTerm)
                                    || pp.GivenName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.MiddleNames != null
                                && (
                                    pp.MiddleNames.Contains(rawTerm)
                                    || pp.MiddleNames.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.FamilyName != null
                                && (
                                    pp.FamilyName.Contains(rawTerm)
                                    || pp.FamilyName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.FirstName != null
                                && (
                                    pp.FirstName.Contains(rawTerm)
                                    || pp.FirstName.ToLower().Contains(term)
                                )
                            )
                            || (
                                pp.LastName != null
                                && (
                                    pp.LastName.Contains(rawTerm)
                                    || pp.LastName.ToLower().Contains(term)
                                )
                            )
                        )
                    )
                    || _dbContext.PartyOrganizations.Any(po =>
                        !po.IsDeleted
                        && po.PartyId == p.Id
                        && (po.LegalName.Contains(rawTerm) || po.LegalName.ToLower().Contains(term))
                    )
                );
            }
        }

        var totalCount = await query.CountAsync(ct);

        IOrderedQueryable<Party> orderedQuery = (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "name_asc" or "displayname" or "name" => query
                .OrderBy(e => e.DisplayName)
                .ThenByDescending(e => e.CreatedAt),
            "name_desc" => query
                .OrderByDescending(e => e.DisplayName)
                .ThenByDescending(e => e.CreatedAt),
            "oldest" or "created_asc" => query.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id),
            _ => query.OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id),
        };

        var items = await orderedQuery.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyDictionary<Guid, PartyDirectorySummary>> GetDirectorySummariesAsync(
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken ct = default
    )
    {
        if (partyIds.Count == 0)
        {
            return new Dictionary<Guid, PartyDirectorySummary>();
        }

        var people = await _dbContext
            .PartyPeople.AsNoTracking()
            .Where(p => !p.IsDeleted && partyIds.Contains(p.PartyId))
            .Select(p => new
            {
                p.PartyId,
                p.FullName,
                p.FirstName,
                p.LastName,
            })
            .ToListAsync(ct);

        var organizations = await _dbContext
            .PartyOrganizations.AsNoTracking()
            .Where(o => !o.IsDeleted && partyIds.Contains(o.PartyId))
            .Select(o => new { o.PartyId, o.LegalName })
            .ToListAsync(ct);

        var contacts = await _dbContext
            .ContactPoints.AsNoTracking()
            .Where(c => !c.IsDeleted && partyIds.Contains(c.PartyId))
            .OrderByDescending(c => c.IsPrimary)
            .ThenBy(c => c.CreatedAt)
            .Select(c => new
            {
                c.PartyId,
                c.Type,
                c.Value,
            })
            .ToListAsync(ct);

        var roles = await _dbContext
            .PartyRoles.AsNoTracking()
            .Where(r => !r.IsDeleted && partyIds.Contains(r.PartyId))
            .OrderBy(r => r.CreatedAt)
            .Select(r => new { r.PartyId, r.RoleType })
            .ToListAsync(ct);

        var personByParty = people
            .GroupBy(p => p.PartyId)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var first = g.First();
                    if (!string.IsNullOrWhiteSpace(first.FullName))
                    {
                        return first.FullName;
                    }
                    var combined = $"{first.FirstName} {first.LastName}".Trim();
                    return string.IsNullOrWhiteSpace(combined) ? null : combined;
                }
            );

        var orgByParty = organizations
            .GroupBy(o => o.PartyId)
            .ToDictionary(g => g.Key, g => (string?)g.First().LegalName);

        var contactsByParty = contacts
            .GroupBy(c => c.PartyId)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var phone = g.FirstOrDefault(c => c.Type == ContactPointType.Phone)?.Value;
                    var email = g.FirstOrDefault(c => c.Type == ContactPointType.Email)?.Value;
                    return (Phone: phone, Email: email);
                }
            );

        var rolesByParty = roles
            .GroupBy(r => r.PartyId)
            .ToDictionary(
                g => g.Key,
                g =>
                    (IReadOnlyList<string>)
                        g.Select(r => r.RoleType.ToString())
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToList()
            );

        var result = new Dictionary<Guid, PartyDirectorySummary>(partyIds.Count);
        foreach (var partyId in partyIds)
        {
            personByParty.TryGetValue(partyId, out var fullName);
            orgByParty.TryGetValue(partyId, out var legalName);
            contactsByParty.TryGetValue(partyId, out var contactPair);
            rolesByParty.TryGetValue(partyId, out var roleList);

            result[partyId] = new PartyDirectorySummary(
                fullName,
                legalName,
                contactPair.Phone,
                contactPair.Email,
                roleList ?? []
            );
        }

        return result;
    }
}
