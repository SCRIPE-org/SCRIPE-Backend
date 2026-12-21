using System.Collections.ObjectModel;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Utilities;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Fallback <see cref="IPersonnelDirectorySource"/> backed by PartyKernel's <see cref="PartyPerson"/>
/// directory and OrganizationCore branch validation when HRMS is absent or disabled for a tenant.
/// </summary>
public sealed class PartyKernelPersonnelDirectoryReader : IPersonnelDirectorySource
{
    private const int MinPageSize = 1;
    private const int MaxPageSize = 50;

    private readonly IPartyPersonRepository _personRepository;
    private readonly IContactPointRepository _contactPointRepository;
    private readonly IBranchReader? _branchReader;

    /// <summary>
    /// Initializes a new instance of the <see cref="PartyKernelPersonnelDirectoryReader"/> class.
    /// </summary>
    public PartyKernelPersonnelDirectoryReader(
        IPartyPersonRepository personRepository,
        IContactPointRepository contactPointRepository,
        IBranchReader? branchReader = null
    )
    {
        _personRepository = personRepository;
        _contactPointRepository = contactPointRepository;
        _branchReader = branchReader;
    }

    /// <inheritdoc />
    public PersonnelSource Source => PersonnelSource.PartyKernel;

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

        var row = await PartyKernelPersonnelLookupHelper
            .SelectProjection(
                PartyKernelPersonnelLookupHelper
                    .BasePersonQuery(_personRepository, tenantId)
                    .Where(p => p.Id == personnelId || p.PartyId == personnelId)
            )
            .FirstOrDefaultAsync(ct);

        if (row is null)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "The referenced personnel record was not found."
            );
        }

        var emails = await PartyKernelPersonnelLookupHelper.LoadEmailsByPartyIdsAsync(
            _contactPointRepository,
            tenantId,
            [row.PartyId],
            ct
        );
        emails.TryGetValue(row.PartyId, out var email);

        return PartyKernelPersonnelLookupHelper.MapSummary(tenantId, row, email);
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

        var rows = await PartyKernelPersonnelLookupHelper
            .SelectProjection(
                PartyKernelPersonnelLookupHelper
                    .BasePersonQuery(_personRepository, tenantId)
                    .Where(p => distinctIds.Contains(p.Id) || distinctIds.Contains(p.PartyId))
            )
            .ToListAsync(ct);

        if (rows.Count == 0)
        {
            return ReadOnlyDictionary<Guid, PersonnelSummary>.Empty;
        }

        var emails = await PartyKernelPersonnelLookupHelper.LoadEmailsByPartyIdsAsync(
            _contactPointRepository,
            tenantId,
            rows.Select(r => r.PartyId).Distinct().ToArray(),
            ct
        );

        var requestedSet = distinctIds.ToHashSet();
        var result = new Dictionary<Guid, PersonnelSummary>(rows.Count);
        foreach (var row in rows)
        {
            emails.TryGetValue(row.PartyId, out var email);
            var summary = PartyKernelPersonnelLookupHelper.MapSummary(tenantId, row, email);
            if (requestedSet.Contains(row.PersonId))
            {
                result[row.PersonId] = summary;
            }
            if (requestedSet.Contains(row.PartyId))
            {
                result.TryAdd(row.PartyId, summary);
            }
        }

        return result;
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

        var links = await PartyKernelPersonnelLookupHelper
            .BasePersonQuery(_personRepository, tenantId)
            .Where(p =>
                p.PartyNavigation.IsActive
                && (
                    p.PartyNavigation.LinkedCustomerAccountId == identityUserId
                    || p.PartyNavigation.LinkedAdminId == identityUserId
                )
            )
            .Select(p => p.Id)
            .Take(2)
            .ToListAsync(ct);

        return links.Count == 1 ? links[0] : null;
    }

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
        var query = PartyKernelPersonnelLookupHelper
            .BasePersonQuery(_personRepository, tenantId)
            .Where(p => p.PartyNavigation.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.PartyNavigation.DisplayName.ToLower().Contains(term)
                || (p.FullName != null && p.FullName.ToLower().Contains(term))
                || (p.FirstName != null && p.FirstName.ToLower().Contains(term))
                || (p.LastName != null && p.LastName.ToLower().Contains(term))
            );
        }

        var rows = await PartyKernelPersonnelLookupHelper
            .SelectProjection(
                query
                    .OrderBy(p => p.PartyNavigation.DisplayName)
                    .ThenBy(p => p.FirstName)
                    .ThenBy(p => p.LastName)
                    .Take(boundedSize)
            )
            .ToListAsync(ct);

        if (rows.Count == 0)
        {
            return Array.Empty<PersonnelSummary>();
        }

        var emails = await PartyKernelPersonnelLookupHelper.LoadEmailsByPartyIdsAsync(
            _contactPointRepository,
            tenantId,
            rows.Select(r => r.PartyId).Distinct().ToArray(),
            ct
        );

        return rows.Select(row =>
            {
                emails.TryGetValue(row.PartyId, out var email);
                return PartyKernelPersonnelLookupHelper.MapSummary(tenantId, row, email);
            })
            .ToList();
    }
}
