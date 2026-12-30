using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Contacts.Infrastructure.Persistence;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Persistence.Repositories;

/// <summary>
/// Contact repository implementation
/// </summary>
public class ContactRepository : Repository<Contact, Guid>, IContactRepository
{
    private readonly ContactsDbContext _dbContext;

    public ContactRepository(ContactsDbContext context)
        : base(context)
    {
        _dbContext = context;
    }

    public Task<(IReadOnlyList<Contact> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, null, null, true, ct);

    public Task<(IReadOnlyList<Contact> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        ContactType? typeFilter,
        string? sortBy,
        bool searchContactPoints = true,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, typeFilter, sortBy, searchContactPoints, true, ct);

    public async Task<(IReadOnlyList<Contact> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        ContactType? typeFilter,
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

        var query = AsNoTracking().Where(new NotDeletedSpec<Contact>());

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
                    || _dbContext.PersonProfiles.Any(pp =>
                        !pp.IsDeleted
                        && pp.ContactId == p.Id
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
                    || _dbContext.OrganizationProfiles.Any(po =>
                        !po.IsDeleted
                        && po.ContactId == p.Id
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
                        && cp.ContactId == p.Id
                        && (cp.Value.Contains(rawTerm) || cp.Value.ToLower().Contains(term))
                    )
                );
            }
            else if (searchContactPoints)
            {
                query = query.Where(p =>
                    p.DisplayName.Contains(rawTerm)
                    || p.DisplayName.ToLower().Contains(term)
                    || _dbContext.PersonProfiles.Any(pp =>
                        !pp.IsDeleted
                        && pp.ContactId == p.Id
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
                    || _dbContext.OrganizationProfiles.Any(po =>
                        !po.IsDeleted
                        && po.ContactId == p.Id
                        && (po.LegalName.Contains(rawTerm) || po.LegalName.ToLower().Contains(term))
                    )
                    || _dbContext.ContactPoints.Any(cp =>
                        !cp.IsDeleted
                        && cp.ContactId == p.Id
                        && (cp.Value.Contains(rawTerm) || cp.Value.ToLower().Contains(term))
                    )
                );
            }
            else if (searchTaxId)
            {
                query = query.Where(p =>
                    p.DisplayName.Contains(rawTerm)
                    || p.DisplayName.ToLower().Contains(term)
                    || _dbContext.PersonProfiles.Any(pp =>
                        !pp.IsDeleted
                        && pp.ContactId == p.Id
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
                    || _dbContext.OrganizationProfiles.Any(po =>
                        !po.IsDeleted
                        && po.ContactId == p.Id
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
                    || _dbContext.PersonProfiles.Any(pp =>
                        !pp.IsDeleted
                        && pp.ContactId == p.Id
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
                    || _dbContext.OrganizationProfiles.Any(po =>
                        !po.IsDeleted
                        && po.ContactId == p.Id
                        && (po.LegalName.Contains(rawTerm) || po.LegalName.ToLower().Contains(term))
                    )
                );
            }
        }

        var totalCount = await query.CountAsync(ct);

        IOrderedQueryable<Contact> orderedQuery = (sortBy?.Trim().ToLowerInvariant()) switch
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

    public async Task<
        IReadOnlyDictionary<Guid, ContactDirectorySummary>
    > GetDirectorySummariesAsync(
        IReadOnlyCollection<Guid> contactIds,
        CancellationToken ct = default
    )
    {
        if (contactIds.Count == 0)
        {
            return new Dictionary<Guid, ContactDirectorySummary>();
        }

        var people = await _dbContext
            .PersonProfiles.AsNoTracking()
            .Where(p => !p.IsDeleted && contactIds.Contains(p.ContactId))
            .Select(p => new
            {
                p.ContactId,
                p.FullName,
                p.FirstName,
                p.LastName,
            })
            .ToListAsync(ct);

        var organizations = await _dbContext
            .OrganizationProfiles.AsNoTracking()
            .Where(o => !o.IsDeleted && contactIds.Contains(o.ContactId))
            .Select(o => new { o.ContactId, o.LegalName })
            .ToListAsync(ct);

        var contacts = await _dbContext
            .ContactPoints.AsNoTracking()
            .Where(c => !c.IsDeleted && contactIds.Contains(c.ContactId))
            .OrderByDescending(c => c.IsPrimary)
            .ThenBy(c => c.CreatedAt)
            .Select(c => new
            {
                c.ContactId,
                c.Type,
                c.Value,
            })
            .ToListAsync(ct);

        var roles = await _dbContext
            .ContactRoles.AsNoTracking()
            .Where(r => !r.IsDeleted && contactIds.Contains(r.ContactId))
            .OrderBy(r => r.CreatedAt)
            .Select(r => new { r.ContactId, r.RoleType })
            .ToListAsync(ct);

        var personByContact = people
            .GroupBy(p => p.ContactId)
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

        var orgByContact = organizations
            .GroupBy(o => o.ContactId)
            .ToDictionary(g => g.Key, g => (string?)g.First().LegalName);

        var contactsByContact = contacts
            .GroupBy(c => c.ContactId)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var phone = g.FirstOrDefault(c => c.Type == ContactPointType.Phone)?.Value;
                    var email = g.FirstOrDefault(c => c.Type == ContactPointType.Email)?.Value;
                    return (Phone: phone, Email: email);
                }
            );

        var rolesByContact = roles
            .GroupBy(r => r.ContactId)
            .ToDictionary(
                g => g.Key,
                g =>
                    (IReadOnlyList<string>)
                        g.Select(r => r.RoleType.ToString())
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToList()
            );

        var result = new Dictionary<Guid, ContactDirectorySummary>(contactIds.Count);
        foreach (var contactId in contactIds)
        {
            personByContact.TryGetValue(contactId, out var fullName);
            orgByContact.TryGetValue(contactId, out var legalName);
            contactsByContact.TryGetValue(contactId, out var contactPair);
            rolesByContact.TryGetValue(contactId, out var roleList);

            result[contactId] = new ContactDirectorySummary(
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
