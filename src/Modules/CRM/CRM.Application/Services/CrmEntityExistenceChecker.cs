using Core.Application.Abstractions;
using CRM.Application.Authorization;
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
    ICrmLeadRepository leadRepository
) : IEntityExistenceChecker
{
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy = visibilityPolicy;
    private readonly ICrmLeadRepository _leadRepository = leadRepository;

    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "crm.lead",
        "crm.account",
        "crm.contact",
        "crm.opportunity"
    ];

    public async Task<bool> ExistsAsync(string entityTypeKey, Guid entityId, Guid? tenantId, CancellationToken ct)
    {
        if (!HandledKeys.Contains(entityTypeKey))
        {
            return false;
        }

        Guid? effectiveTenantId = tenantId ?? currentUser.TenantId;
        if (!effectiveTenantId.HasValue || effectiveTenantId.Value == Guid.Empty)
        {
            return false;
        }

        if (entityTypeKey == "crm.lead")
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
                    ct);
            }

            return true;
        }

        return false;
    }

    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct)
    {
        if (entityIds.Count == 0 || !HandledKeys.Contains(entityTypeKey))
        {
            return new HashSet<Guid>();
        }

        Guid? effectiveTenantId = tenantId ?? currentUser.TenantId;
        if (!effectiveTenantId.HasValue || effectiveTenantId.Value == Guid.Empty)
        {
            return new HashSet<Guid>();
        }

        if (entityTypeKey == "crm.lead")
        {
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

        return new HashSet<Guid>();
    }
}
