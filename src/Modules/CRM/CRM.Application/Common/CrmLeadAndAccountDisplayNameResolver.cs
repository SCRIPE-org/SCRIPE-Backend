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
        ICrmContactDirectoryReadService? partyReadService,
        ICrmAccountPartyRefRepository? accountRepository,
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
                : new Dictionary<Guid, CrmAccountPartyRef>();

        var partyIds = CollectLeadPartyIds(leads, accountsById, tenantId);
        var partySummaries = await CrmDisplayNameResolutionHelper.BatchResolvePartiesAsync(
            partyReadService,
            partyIds,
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
                partySummaries,
                userNames,
                teamNames
            );
        }

        return results;
    }

    private static HashSet<Guid> CollectLeadPartyIds(
        IReadOnlyCollection<CrmLead> leads,
        IReadOnlyDictionary<Guid, CrmAccountPartyRef> accountsById,
        Guid tenantId
    )
    {
        var partyIds = new HashSet<Guid>();
        foreach (var lead in leads)
        {
            if (lead.VerifiedPartyId.HasValue && lead.VerifiedPartyId.Value != Guid.Empty)
                partyIds.Add(lead.VerifiedPartyId.Value);
            if (lead.OrganizationPartyId.HasValue && lead.OrganizationPartyId.Value != Guid.Empty)
                partyIds.Add(lead.OrganizationPartyId.Value);
            if (lead.PersonPartyId.HasValue && lead.PersonPartyId.Value != Guid.Empty)
                partyIds.Add(lead.PersonPartyId.Value);
        }
        foreach (var acc in accountsById.Values)
        {
            if (acc.TenantId == tenantId && acc.PartyId != Guid.Empty)
                partyIds.Add(acc.PartyId);
        }
        return partyIds;
    }

    private static CrmRecordDisplayNames BuildLeadDisplayNames(
        CrmLead lead,
        Guid tenantId,
        IReadOnlyDictionary<Guid, CrmAccountPartyRef> accountsById,
        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto> partySummaries,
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
            && partySummaries.TryGetValue(accRef.PartyId, out var accParty)
        )
        {
            accountName = accParty.LegalNameEn;
        }
        else if (
            lead.OrganizationPartyId.HasValue
            && partySummaries.TryGetValue(lead.OrganizationPartyId.Value, out var orgParty)
        )
        {
            accountName = orgParty.LegalNameEn;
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
            lead.PersonPartyId.HasValue
            && partySummaries.TryGetValue(lead.PersonPartyId.Value, out var personParty)
        )
        {
            contactName = personParty.LegalNameEn;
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

        string? partyName = null;
        if (
            lead.VerifiedPartyId.HasValue
            && partySummaries.TryGetValue(lead.VerifiedPartyId.Value, out var verified)
        )
            partyName = verified.LegalNameEn;
        partyName ??= accountName ?? contactName;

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
            PartyDisplayName: partyName,
            AccountDisplayName: accountName,
            PrimaryContactName: contactName,
            OwnerDisplayName: ownerName
        );
    }
}
