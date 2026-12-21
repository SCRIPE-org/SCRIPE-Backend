using System.Collections.ObjectModel;
using Core.Application.Abstractions.Personnel;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Query projection and email-hydration helpers for <see cref="PartyKernelPersonnelDirectoryReader"/>.
/// </summary>
internal static class PartyKernelPersonnelLookupHelper
{
    internal sealed record PersonProjection(
        Guid PersonId,
        Guid PartyId,
        string DisplayName,
        string? FullName,
        string? FirstName,
        string? LastName,
        bool IsActive,
        Guid? LinkedCustomerAccountId,
        Guid? LinkedAdminId
    );

    internal static IQueryable<PartyPerson> BasePersonQuery(
        IPartyPersonRepository personRepository,
        Guid tenantId
    ) =>
        personRepository
            .AsNoTracking()
            .Where(p =>
                p.TenantId == tenantId
                && !p.IsDeleted
                && !p.PartyNavigation.IsDeleted
                && p.PartyNavigation.TenantId == tenantId
                && p.PartyNavigation.Type == PartyType.Person
            );

    internal static IQueryable<PersonProjection> SelectProjection(IQueryable<PartyPerson> query) =>
        query.Select(p => new PersonProjection(
            p.Id,
            p.PartyId,
            p.PartyNavigation.DisplayName,
            p.FullName,
            p.FirstName,
            p.LastName,
            p.PartyNavigation.IsActive,
            p.PartyNavigation.LinkedCustomerAccountId,
            p.PartyNavigation.LinkedAdminId
        ));

    internal static async Task<IReadOnlyDictionary<Guid, string>> LoadEmailsByPartyIdsAsync(
        IContactPointRepository contactPointRepository,
        Guid tenantId,
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken ct
    )
    {
        if (partyIds.Count == 0)
        {
            return ReadOnlyDictionary<Guid, string>.Empty;
        }

        var points = await contactPointRepository
            .AsNoTracking()
            .Where(cp =>
                cp.TenantId == tenantId
                && !cp.IsDeleted
                && cp.Type == ContactPointType.Email
                && partyIds.Contains(cp.PartyId)
            )
            .OrderByDescending(cp => cp.IsPrimary)
            .ThenBy(cp => cp.Id)
            .Select(cp => new { cp.PartyId, cp.Value })
            .ToListAsync(ct);

        var emails = new Dictionary<Guid, string>();
        foreach (var point in points)
        {
            if (!string.IsNullOrWhiteSpace(point.Value))
            {
                emails.TryAdd(point.PartyId, point.Value);
            }
        }

        return emails;
    }

    internal static PersonnelSummary MapSummary(Guid tenantId, PersonProjection row, string? email)
    {
        var fullName =
            !string.IsNullOrWhiteSpace(row.DisplayName) ? row.DisplayName.Trim()
            : !string.IsNullOrWhiteSpace(row.FullName) ? row.FullName.Trim()
            : $"{row.FirstName} {row.LastName}".Trim();

        return new PersonnelSummary(
            row.PersonId,
            tenantId,
            fullName,
            email,
            row.IsActive,
            PersonnelSource.PartyKernel,
            row.LinkedCustomerAccountId ?? row.LinkedAdminId,
            PartyId: row.PartyId,
            PrimaryBranchId: null
        );
    }
}
