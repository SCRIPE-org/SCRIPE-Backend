using Core.Application.Abstractions.Crm;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Common;

/// <summary>
/// Batch display-name hydrator specifically for CRM Leads, extracted from <see cref="CrmDisplayNameResolutionHelper"/>.
/// </summary>
internal static class CrmLeadAndAccountDisplayNameResolver
{
    public static async Task<IReadOnlyDictionary<Guid, CrmRecordDisplayNames>> ResolveForLeadsAsync(
        Guid tenantId,
        IReadOnlyCollection<CrmLead> leads,
        ICrmContactDirectoryReadService? contactReadService,
        ICrmAccountContactRefRepository? accountRepository,
        ICrmTenantUserLookupReader? userLookupReader,
        ICrmTenantTeamLookupReader? teamLookupReader,
        CancellationToken ct
    )
    {
        var results = new Dictionary<Guid, CrmRecordDisplayNames>(leads.Count);
        if (leads.Count == 0)
            return results;

        var accountIds = leads
            .SelectMany(l => new[] { l.AccountId, l.ConvertedAccountId })
            .Where(id => id.HasValue && id.Value != Guid.Empty)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var accountsById =
            accountRepository != null && accountIds.Count > 0
                ? await accountRepository.GetByIdsAsync(accountIds, ct)
                : new Dictionary<Guid, CrmAccountContactRef>();

        var canonicalContactIds = CollectLeadContactIds(leads, accountsById, tenantId);
        var contactSummaries = await CrmDisplayNameResolutionHelper.BatchResolveContactsAsync(
            contactReadService,
            canonicalContactIds,
            ct
        );

        var ownerUserIds = leads
            .Where(l => l.OwnerUserId.HasValue && l.OwnerUserId.Value != Guid.Empty)
            .Select(l => l.OwnerUserId!.Value)
            .Distinct()
            .ToList();
        var ownerTeamIds = leads
            .Where(l => l.OwnerTeamId.HasValue && l.OwnerTeamId.Value != Guid.Empty)
            .Select(l => l.OwnerTeamId!.Value)
            .Distinct()
            .ToList();

        var userNames =
            userLookupReader != null && ownerUserIds.Count > 0
                ? await userLookupReader.GetUserDisplayNamesAsync(tenantId, ownerUserIds, ct)
                : new Dictionary<Guid, string>();
        var teamNames =
            teamLookupReader != null && ownerTeamIds.Count > 0
                ? await teamLookupReader.GetTeamDisplayNamesAsync(tenantId, ownerTeamIds, ct)
                : new Dictionary<Guid, string>();

        foreach (var lead in leads)
        {
            results[lead.Id] = BuildLeadDisplayNames(
                lead,
                tenantId,
                accountsById,
                contactSummaries,
                userNames,
                teamNames
            );
        }

        return results;
    }

    private static HashSet<Guid> CollectLeadContactIds(
        IReadOnlyCollection<CrmLead> leads,
        IReadOnlyDictionary<Guid, CrmAccountContactRef> accountsById,
        Guid tenantId
    )
    {
        var canonicalContactIds = new HashSet<Guid>();
        foreach (var lead in leads)
        {
            if (lead.VerifiedContactId.HasValue && lead.VerifiedContactId.Value != Guid.Empty)
                canonicalContactIds.Add(lead.VerifiedContactId.Value);
            if (lead.OrganizationContactId.HasValue && lead.OrganizationContactId.Value != Guid.Empty)
                canonicalContactIds.Add(lead.OrganizationContactId.Value);
            if (lead.PersonContactId.HasValue && lead.PersonContactId.Value != Guid.Empty)
                canonicalContactIds.Add(lead.PersonContactId.Value);
        }
        foreach (var acc in accountsById.Values)
        {
            if (acc.TenantId == tenantId && acc.CanonicalContactId != Guid.Empty)
                canonicalContactIds.Add(acc.CanonicalContactId);
        }
        return canonicalContactIds;
    }

    private static CrmRecordDisplayNames BuildLeadDisplayNames(
        CrmLead lead,
        Guid tenantId,
        IReadOnlyDictionary<Guid, CrmAccountContactRef> accountsById,
        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto> contactSummaries,
        IReadOnlyDictionary<Guid, string> userNames,
        IReadOnlyDictionary<Guid, string> teamNames
    )
    {
        string? accountName = null;
        var accId = lead.AccountId ?? lead.ConvertedAccountId;
        if (
            accId.HasValue
            && accountsById.TryGetValue(accId.Value, out var accRef)
            && accRef.TenantId == tenantId
            && contactSummaries.TryGetValue(accRef.CanonicalContactId, out var accContact)
        )
        {
            accountName = accContact.LegalNameEn;
        }
        else if (
            lead.OrganizationContactId.HasValue
            && contactSummaries.TryGetValue(lead.OrganizationContactId.Value, out var orgContact)
        )
        {
            accountName = orgContact.LegalNameEn;
        }
        else if (!string.IsNullOrWhiteSpace(lead.CompanyName))
        {
            accountName = lead.CompanyName.Trim();
        }
        else if (!string.IsNullOrWhiteSpace(lead.SubmissionCompanyName))
        {
            accountName = lead.SubmissionCompanyName.Trim();
        }

        string? contactName;
        if (
            lead.PersonContactId.HasValue
            && contactSummaries.TryGetValue(lead.PersonContactId.Value, out var personContact)
        )
        {
            contactName = personContact.LegalNameEn;
        }
        else
        {
            var full = $"{lead.FirstName} {lead.LastName}".Trim();
            contactName =
                !string.IsNullOrWhiteSpace(full) ? full
                : !string.IsNullOrWhiteSpace(lead.SubmissionContactName)
                    ? lead.SubmissionContactName.Trim()
                : !string.IsNullOrWhiteSpace(lead.ContactName) ? lead.ContactName.Trim()
                : null;
        }

        string? canonicalContactName = null;
        if (
            lead.VerifiedContactId.HasValue
            && contactSummaries.TryGetValue(lead.VerifiedContactId.Value, out var verified)
        )
            canonicalContactName = verified.LegalNameEn;
        canonicalContactName ??= accountName ?? contactName;

        string? ownerName = null;
        if (
            lead.OwnerUserId.HasValue
            && userNames.TryGetValue(lead.OwnerUserId.Value, out var resolvedUser)
        )
            ownerName = resolvedUser;
        else if (
            lead.OwnerTeamId.HasValue
            && teamNames.TryGetValue(lead.OwnerTeamId.Value, out var resolvedTeam)
        )
            ownerName = resolvedTeam;

        return new CrmRecordDisplayNames(
            CanonicalContactDisplayName: canonicalContactName,
            AccountDisplayName: accountName,
            PrimaryContactName: contactName,
            OwnerDisplayName: ownerName
        );
    }
}
