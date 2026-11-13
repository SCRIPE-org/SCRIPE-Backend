using Core.Application.Abstractions;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Services;

/// <summary>
/// Dispatches existence checks for CRM entity types ("crm.lead", "crm.account", "crm.contact", "crm.opportunity").
/// Strictly adheres to the Non-Oracle rule:
/// Returns false if record does not exist, belongs to another tenant, is deleted,
/// or falls outside the caller's D4/B visibility scope (Owner, Assigned Team, or active CrmRecordManagerGrant).
/// </summary>
public sealed class CrmEntityExistenceChecker(
    ICurrentUser currentUser,
    ICrmRecordVisibilityPolicy visibilityPolicy,
    ICrmLeadRepository leadRepository,
    ICrmOpportunityRepository opportunityRepository,
    ICrmAccountPartyRefRepository accountRepository,
    ICrmContactPartyRefRepository contactRepository
) : IEntityExistenceChecker
{
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy = visibilityPolicy;
    private readonly ICrmLeadRepository _leadRepository = leadRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository = opportunityRepository;
    private readonly ICrmAccountPartyRefRepository _accountRepository = accountRepository;
    private readonly ICrmContactPartyRefRepository _contactRepository = contactRepository;

    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "crm.lead",
        "crm.account",
        "crm.contact",
        "crm.opportunity",
    ];

    private static string NormalizeKey(string key) =>
        key?.ToLowerInvariant() switch
        {
            "crm.account" or "crm.accounts" or "crm_account" or "account" or "accounts" => "crm.account",
            "crm.contact" or "crm.contacts" or "crm_contact" or "contact" or "contacts" => "crm.contact",
            "crm.lead" or "crm.leads" or "crm_lead" or "lead" or "leads" => "crm.lead",
            "crm.opportunity"
            or "crm.opportunities"
            or "crm_opportunity"
            or "opportunity"
            or "opportunities"
            or "crm.deal"
            or "crm.deals"
            or "deal"
            or "deals" => "crm.opportunity",
            var other => other ?? string.Empty,
        };

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var normalizedKey = NormalizeKey(entityTypeKey);
        if (!HandledKeys.Contains(normalizedKey))
        {
            return false;
        }

        Guid? effectiveTenantId = tenantId ?? currentUser.TenantId;
        if (!effectiveTenantId.HasValue || effectiveTenantId.Value == Guid.Empty)
        {
            return false;
        }

        if (normalizedKey == "crm.lead")
        {
            var lead = await _leadRepository.GetByIdAsync(entityId, ct);
            if (lead == null || lead.TenantId != effectiveTenantId.Value || lead.IsDeleted)
            {
                return false;
            }

            if (currentUser.Id.HasValue && currentUser.Id.Value != Guid.Empty)
            {
                var callerTeamIds = Array.Empty<Guid>();
                return await _visibilityPolicy.CanViewRecordAsync(
                    lead,
                    effectiveTenantId.Value,
                    currentUser.Id.Value,
                    callerTeamIds,
                    DateTime.UtcNow,
                    CrmGrantEntityType.Lead,
                    ct
                );
            }

            return true;
        }

        if (normalizedKey == "crm.opportunity")
        {
            var opp = await _opportunityRepository.GetByIdAsync(entityId, ct);
            if (opp == null || opp.TenantId != effectiveTenantId.Value || opp.IsDeleted)
            {
                return false;
            }

            if (currentUser.Id.HasValue && currentUser.Id.Value != Guid.Empty)
            {
                var callerTeamIds = Array.Empty<Guid>();
                return await _visibilityPolicy.CanViewRecordAsync(
                    opp,
                    effectiveTenantId.Value,
                    currentUser.Id.Value,
                    callerTeamIds,
                    DateTime.UtcNow,
                    CrmGrantEntityType.Opportunity,
                    ct
                );
            }

            return true;
        }

        if (normalizedKey == "crm.account")
        {
            var acc = await _accountRepository.GetByIdAsync(entityId, ct);
            if (acc == null || acc.TenantId != effectiveTenantId.Value || acc.IsDeleted)
            {
                return false;
            }

            if (currentUser.Id.HasValue && currentUser.Id.Value != Guid.Empty)
            {
                var callerTeamIds = Array.Empty<Guid>();
                return await _visibilityPolicy.CanViewRecordAsync(
                    acc,
                    effectiveTenantId.Value,
                    currentUser.Id.Value,
                    callerTeamIds,
                    DateTime.UtcNow,
                    CrmGrantEntityType.Account,
                    ct
                );
            }

            return true;
        }

        if (normalizedKey == "crm.contact")
        {
            var contact = await _contactRepository.GetByIdAsync(entityId, ct);
            if (contact == null || contact.TenantId != effectiveTenantId.Value || contact.IsDeleted)
            {
                return false;
            }

            if (currentUser.Id.HasValue && currentUser.Id.Value != Guid.Empty)
            {
                var callerTeamIds = Array.Empty<Guid>();
                return await _visibilityPolicy.CanViewRecordAsync(
                    contact,
                    effectiveTenantId.Value,
                    currentUser.Id.Value,
                    callerTeamIds,
                    DateTime.UtcNow,
                    CrmGrantEntityType.Contact,
                    ct
                );
            }

            return true;
        }

        return false;
    }

    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var normalizedKey = NormalizeKey(entityTypeKey);
        if (entityIds.Count == 0 || !HandledKeys.Contains(normalizedKey))
        {
            return new HashSet<Guid>();
        }

        Guid? effectiveTenantId = tenantId ?? currentUser.TenantId;
        if (!effectiveTenantId.HasValue || effectiveTenantId.Value == Guid.Empty)
        {
            return new HashSet<Guid>();
        }

        var result = new HashSet<Guid>();
        foreach (var id in entityIds)
        {
            if (await ExistsAsync(entityTypeKey, id, effectiveTenantId, ct))
            {
                result.Add(id);
            }
        }
        return result;
    }
}
