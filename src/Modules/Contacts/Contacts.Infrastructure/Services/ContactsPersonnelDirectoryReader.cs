using System.Collections.ObjectModel;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Utilities;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Fallback <see cref="IPersonnelDirectorySource"/> backed by Contacts's <see cref="PersonProfile"/>
/// directory and OrganizationCore branch validation when HRMS is absent or disabled for a tenant.
/// </summary>
public sealed class ContactsPersonnelDirectoryReader : IPersonnelDirectorySource
{
    private const int MinPageSize = 1;
    private const int MaxPageSize = 50;

    private readonly IPersonProfileRepository _personRepository;
    private readonly IContactPointRepository _contactPointRepository;
    private readonly IBranchReader? _branchReader;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContactsPersonnelDirectoryReader"/> class.
    /// </summary>
    public ContactsPersonnelDirectoryReader(
        IPersonProfileRepository personRepository,
        IContactPointRepository contactPointRepository,
        IBranchReader? branchReader = null
    )
    {
        _personRepository = personRepository;
        _contactPointRepository = contactPointRepository;
        _branchReader = branchReader;
    }

    /// <inheritdoc />
    public PersonnelSource Source => PersonnelSource.Contacts;

    /// <inheritdoc />
    public string? RequiredFeatureFlag => null;

    /// <inheritdoc />
    public async Task<Result<PersonnelSummary>> GetByIdAsync(
        Guid tenantId,
        Guid personnelId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || personnelId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "The referenced personnel record was not found."
            );
        }

        var matches = await ContactsPersonnelLookupHelper
            .SelectProjection(
                ContactsPersonnelLookupHelper
                    .BasePersonQuery(_personRepository, tenantId)
                    .Where(p => p.Id == personnelId || p.ContactId == personnelId)
            )
            .Take(2)
            .ToListAsync(ct);

        if (matches.Count != 1)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "The referenced personnel record was not found."
            );
        }

        var row = matches[0];
        var emails = await ContactsPersonnelLookupHelper.LoadEmailsByContactIdsAsync(
            _contactPointRepository,
            tenantId,
            [row.ContactId],
            ct
        );
        emails.TryGetValue(row.ContactId, out var email);

        return ContactsPersonnelLookupHelper.MapSummary(tenantId, row, email);
    }

    /// <inheritdoc />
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

        var distinctIds = personnelIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (distinctIds.Length == 0)
        {
            return ReadOnlyDictionary<Guid, PersonnelSummary>.Empty;
        }

        var rows = await ContactsPersonnelLookupHelper
            .SelectProjection(
                ContactsPersonnelLookupHelper
                    .BasePersonQuery(_personRepository, tenantId)
                    .Where(p => distinctIds.Contains(p.Id) || distinctIds.Contains(p.ContactId))
            )
            .ToListAsync(ct);

        if (rows.Count == 0)
        {
            return ReadOnlyDictionary<Guid, PersonnelSummary>.Empty;
        }

        var emails = await ContactsPersonnelLookupHelper.LoadEmailsByContactIdsAsync(
            _contactPointRepository,
            tenantId,
            rows.Select(r => r.ContactId).Distinct().ToArray(),
            ct
        );

        var requestedSet = distinctIds.ToHashSet();
        var result = new Dictionary<Guid, PersonnelSummary>(rows.Count);
        foreach (var row in rows)
        {
            emails.TryGetValue(row.ContactId, out var email);
            var summary = ContactsPersonnelLookupHelper.MapSummary(tenantId, row, email);
            AddAlias(row.PersonId, summary);
            if (row.ContactId != row.PersonId)
                AddAlias(row.ContactId, summary);
        }

        return result;

        void AddAlias(Guid id, PersonnelSummary summary)
        {
            // A profile ID can equal another person's contact ID. Never prefer either owner.
            if (requestedSet.Contains(id) && !result.TryAdd(id, summary))
            {
                result.Remove(id);
                requestedSet.Remove(id);
            }
        }
    }

    /// <inheritdoc />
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

        var people = ContactsPersonnelLookupHelper.BasePersonQuery(_personRepository, tenantId);
        var links = await people
            .Where(p =>
                p.ContactNavigation.IsActive && p.ContactNavigation.LinkedUserId == identityUserId
            )
            .Select(p => new
            {
                p.Id,
                Ambiguous = people.Any(other => other.ContactId == p.Id && other.Id != p.Id),
            })
            .Take(2)
            .ToListAsync(ct);

        return links.Count == 1 && !links[0].Ambiguous ? links[0].Id : null;
    }

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<Guid, IReadOnlySet<Guid>>> GetActiveBranchIdsByPersonnelAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> personnelIds,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<Guid, IReadOnlySet<Guid>>>(
            ReadOnlyDictionary<Guid, IReadOnlySet<Guid>>.Empty
        );

    /// <inheritdoc />
    public Task<IReadOnlyCollection<Guid>> GetAssignedOrganizationUnitIdsForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyCollection<Guid>>(Array.Empty<Guid>());

    /// <inheritdoc />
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

        if (branchId.HasValue)
        {
            if (branchId.Value == Guid.Empty || _branchReader is null)
            {
                return Array.Empty<PersonnelSummary>();
            }

            var branch = await _branchReader.GetByIdAsync(tenantId, branchId.Value, ct);
            if (!branch.IsSuccess || !branch.Value.IsActive)
            {
                return Array.Empty<PersonnelSummary>();
            }
        }

        var boundedSize = Math.Clamp(pageSize, MinPageSize, MaxPageSize);
        var people = ContactsPersonnelLookupHelper.BasePersonQuery(_personRepository, tenantId);
        var query = people.Where(p =>
            p.ContactNavigation.IsActive
            && !people.Any(other => other.ContactId == p.Id && other.Id != p.Id)
        );

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.ContactNavigation.DisplayName.ToLower().Contains(term)
                || (p.FullName != null && p.FullName.ToLower().Contains(term))
                || (p.FirstName != null && p.FirstName.ToLower().Contains(term))
                || (p.LastName != null && p.LastName.ToLower().Contains(term))
            );
        }

        var rows = await ContactsPersonnelLookupHelper
            .SelectProjection(
                query
                    .OrderBy(p => p.ContactNavigation.DisplayName)
                    .ThenBy(p => p.FirstName)
                    .ThenBy(p => p.LastName)
                    .Take(boundedSize)
            )
            .ToListAsync(ct);

        if (rows.Count == 0)
        {
            return Array.Empty<PersonnelSummary>();
        }

        var emails = await ContactsPersonnelLookupHelper.LoadEmailsByContactIdsAsync(
            _contactPointRepository,
            tenantId,
            rows.Select(r => r.ContactId).Distinct().ToArray(),
            ct
        );

        return rows.Select(row =>
            {
                emails.TryGetValue(row.ContactId, out var email);
                return ContactsPersonnelLookupHelper.MapSummary(tenantId, row, email);
            })
            .ToList();
    }
}
