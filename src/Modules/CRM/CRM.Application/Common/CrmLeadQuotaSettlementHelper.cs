using System.Collections.Concurrent;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Common;

/// <summary>
/// Holds an acquired <c>CRM.MaxLeads</c> slot reservation pending lead commit or rollback release.
/// </summary>
internal readonly record struct LeadQuotaReservation(
    bool Reserved,
    Guid? LeaseId,
    bool IsLegacyHold
);

/// <summary>
/// Coordinates pre-commit <c>CRM.MaxLeads</c> quota reservation, failure rollback release,
/// atomic Outbox recovery tagging, and serialized CAS settlement across all lead mutation handlers.
/// </summary>
internal static partial class CrmLeadQuotaSettlementHelper
{
    internal const string QuotaSettlementHandlerName = "CRM.CrmLeadQuotaTransitionedEventHandler";
    private const int MaxCasSyncRetries = 5;

    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> TenantLocks = new();

    public static async Task<Result<LeadQuotaReservation>> TryReserveLeadSlotAsync(
        IQuotaCounterService? quotaCounterService,
        Guid tenantId,
        string correlationKey,
        IFeatureChecker? featureChecker = null,
        CancellationToken ct = default
    )
    {
        if (featureChecker != null)
        {
            var maxLeadsLimit = await featureChecker.GetLimitAsync(tenantId, "CRM.MaxLeads", ct);
            if (maxLeadsLimit == 0)
            {
                return Error.Validation(
                    "CRM_QUOTA_EXCEEDED",
                    "Maximum active leads limit has been reached for your current plan."
                );
            }
        }

        if (quotaCounterService is null)
            return new LeadQuotaReservation(false, null, false);

        var leaseOutcome = await quotaCounterService.TryReserveSlotsAsync(
            tenantId,
            QuotaResourceTypes.CrmLead,
            count: 1,
            ttl: TimeSpan.FromMinutes(30),
            correlationKey: correlationKey,
            ct: ct
        );

        if (leaseOutcome is not null)
        {
            if (!leaseOutcome.Allowed)
            {
                return Error.Validation(
                    "CRM_QUOTA_EXCEEDED",
                    string.IsNullOrWhiteSpace(leaseOutcome.DenialReason)
                        ? "Maximum active leads limit has been reached for your current plan."
                        : leaseOutcome.DenialReason
                );
            }

            return new LeadQuotaReservation(
                Reserved: leaseOutcome.LeaseId.HasValue,
                LeaseId: leaseOutcome.LeaseId,
                IsLegacyHold: false
            );
        }

        var legacyReserved = await quotaCounterService.TryReserveSlotAsync(
            tenantId,
            QuotaResourceTypes.CrmLead,
            ct
        );
        if (!legacyReserved)
        {
            return Error.Validation(
                "CRM_QUOTA_EXCEEDED",
                "Maximum active leads limit has been reached for your current plan."
            );
        }

        return new LeadQuotaReservation(Reserved: true, LeaseId: null, IsLegacyHold: true);
    }

    public static async Task ReleaseReservationAsync(
        IQuotaCounterService? quotaCounterService,
        Guid tenantId,
        LeadQuotaReservation reservation,
        CancellationToken ct = default
    )
    {
        if (quotaCounterService is null || !reservation.Reserved)
            return;

        if (reservation.LeaseId.HasValue)
        {
            await quotaCounterService.ReconcileReservationLeaseAsync(
                reservation.LeaseId.Value,
                actualConfirmedCount: 0,
                ct: ct
            );
            return;
        }

        if (reservation.IsLegacyHold)
        {
            await quotaCounterService.ReleaseReservationAsync(
                tenantId,
                QuotaResourceTypes.CrmLead,
                ct
            );
        }
    }

    public static Guid? RecordTransitionEvent(
        CrmLead lead,
        bool wasCounted,
        LeadQuotaReservation reservation
    )
    {
        var isNowCounted = lead.Status != LeadStatus.Converted;
        return lead.RaiseQuotaTransitionEvent(
            wasCounted,
            isNowCounted,
            DateTime.UtcNow,
            reservation.LeaseId
        );
    }
}
