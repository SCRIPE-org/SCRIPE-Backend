using System.Collections.ObjectModel;
using Core.Application.Abstractions.Personnel;
using Microsoft.EntityFrameworkCore;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Query projection and email-hydration helpers for <see cref="ContactsPersonnelDirectoryReader"/>.
/// </summary>
internal static class ContactsPersonnelLookupHelper
{
    internal sealed record PersonProjection(
        Guid PersonId,
        Guid ContactId,
        string DisplayName,
        string? FullName,
        string? FirstName,
        string? LastName,
        bool IsActive,
        Guid? LinkedCustomerAccountId,
        Guid? LinkedUserId
    );

    internal static IQueryable<PersonProfile> BasePersonQuery(
        IPartyPersonRepository personRepository,
        Guid tenantId
    ) =>
        personRepository
            .AsNoTracking()
            .Where(p =>
                p.TenantId == tenantId
                && !p.IsDeleted
                && !p.ContactNavigation.IsDeleted
                && p.ContactNavigation.TenantId == tenantId
                && p.ContactNavigation.Type == ContactType.Person
            );

    internal static IQueryable<PersonProjection> SelectProjection(IQueryable<PersonProfile> query) =>
        query.Select(p => new PersonProjection(
            p.Id,
            p.ContactId,
            p.ContactNavigation.DisplayName,
            p.FullName,
            p.FirstName,
            p.LastName,
            p.ContactNavigation.IsActive,
            p.ContactNavigation.LinkedCustomerAccountId,
            p.ContactNavigation.LinkedUserId
        ));

    internal static async Task<IReadOnlyDictionary<Guid, string>> LoadEmailsByContactIdsAsync(
        IContactPointRepository contactPointRepository,
        Guid tenantId,
        IReadOnlyCollection<Guid> contactIds,
        CancellationToken ct
    )
    {
        if (contactIds.Count == 0)
        {
            return ReadOnlyDictionary<Guid, string>.Empty;
        }

        var points = await contactPointRepository
            .AsNoTracking()
            .Where(cp =>
                cp.TenantId == tenantId
                && !cp.IsDeleted
                && cp.Type == ContactPointType.Email
                && contactIds.Contains(cp.ContactId)
            )
            .OrderByDescending(cp => cp.IsPrimary)
            .ThenBy(cp => cp.Id)
            .Select(cp => new { cp.ContactId, cp.Value })
            .ToListAsync(ct);

        var emails = new Dictionary<Guid, string>();
        foreach (var point in points)
        {
            if (!string.IsNullOrWhiteSpace(point.Value))
            {
                emails.TryAdd(point.ContactId, point.Value);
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
            PersonnelSource.Contacts,
            row.LinkedCustomerAccountId ?? row.LinkedUserId,
            ContactId: row.ContactId,
            PrimaryBranchId: null
        );
    }
}
