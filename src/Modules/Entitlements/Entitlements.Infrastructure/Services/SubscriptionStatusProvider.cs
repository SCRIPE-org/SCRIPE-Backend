using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Implements ISubscriptionStatusProvider for the Entitlements module.
/// Queries the active subscription and calculates grace period phase.
/// </summary>
public sealed class SubscriptionStatusProvider : ISubscriptionStatusProvider
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly FeatureCache? _featureCache;
    private readonly IRlsElevationScope? _rlsElevation;

    public SubscriptionStatusProvider(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        FeatureCache? featureCache = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _featureCache = featureCache;
        _rlsElevation = rlsElevation;
    }

    public async Task<TenantSubscriptionInfo?> GetTenantSubscriptionInfoAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        if (_featureCache is null)
            return await LoadTenantSubscriptionInfoAsync(tenantId, ct);

        if (_featureCache.TryGetSubscriptionStatus(tenantId, out var cached))
            return cached;

        var gate = _featureCache.GetSubscriptionLock(tenantId);
        await gate.WaitAsync(ct);
        try
        {
            if (_featureCache.TryGetSubscriptionStatus(tenantId, out cached))
                return cached;

            var version = _featureCache.CaptureVersion(tenantId);
            var resolved = await LoadTenantSubscriptionInfoAsync(tenantId, ct);
            _featureCache.TrySetSubscriptionStatusIfUnchanged(tenantId, resolved, version);
            return resolved;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<TenantSubscriptionInfo?> LoadTenantSubscriptionInfoAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.IdentityResolution,
            "SubscriptionStatusProvider.LoadTenantSubscriptionInfoAsync"
        );

        // Get the most relevant subscription (active/trialing/pending/past-due first)
        var subscriptions = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
        var subscription = subscriptions
            .OrderBy(s => GetStatusPriority(s.Status))
            .ThenByDescending(s => s.StartDate)
            .FirstOrDefault();

        if (subscription == null)
            return null;

        var edition = subscription.Edition
            ?? await _editionRepo.GetByIdAsync(subscription.EditionId, ct);
        var gracePeriodDays = edition?.GracePeriodDays ?? 0;

        string? gracePhase = null;
        if (
            subscription.Status == SubscriptionStatus.PastDue
            && subscription.GracePeriodEndsAt.HasValue
        )
        {
            gracePhase = CalculateGracePhase(subscription.GracePeriodEndsAt.Value, gracePeriodDays);
        }

        return new TenantSubscriptionInfo(
            Status: subscription.Status.ToString(),
            EditionName: edition?.Name,
            GracePhase: gracePhase,
            GracePeriodEndsAt: subscription.GracePeriodEndsAt,
            GracePeriodDays: gracePeriodDays
        );
    }

    /// <summary>
    /// Calculates the grace period phase based on edition-aware percentage splits:
    /// Stage 1 (0-50%): Warning  — full access + banner
    /// Stage 2 (50-80%): Reduced — read-only + stronger warning
    /// Stage 3 (80-100%): Fallback — downgraded edition
    /// Past 100%: Expired — no access
    /// </summary>
    private static string CalculateGracePhase(DateTime graceEnd, int gracePeriodDays)
    {
        if (gracePeriodDays <= 0)
            return "Expired"; // No grace period configured = immediate fallback

        var graceStart = graceEnd.AddDays(-gracePeriodDays);
        var now = DateTime.UtcNow;

        if (now >= graceEnd)
            return "Expired";

        var elapsed = (now - graceStart).TotalDays;
        var progress = elapsed / gracePeriodDays;

        return progress switch
        {
            < 0.50 => "Warning", // Stage 1: 0-50%
            < 0.80 => "Reduced", // Stage 2: 50-80%
            _ => "Fallback", // Stage 3: 80-100%
        };
    }

    /// <summary>
    /// Batch query: gets subscription status for multiple tenants at once.
    /// Returns a dictionary keyed by tenant ID. Tenants without subscriptions are omitted.
    /// Uses the same priority ordering as the single-tenant method.
    /// </summary>
    public async Task<Dictionary<Guid, string>> GetBatchSubscriptionStatusAsync(
        IReadOnlyList<Guid> tenantIds,
        CancellationToken ct = default
    )
    {
        if (tenantIds.Count == 0)
            return new Dictionary<Guid, string>();

        var result = new Dictionary<Guid, string>();

        foreach (var tenantId in tenantIds)
        {
            var subscriptions = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
            var subscription = subscriptions
                .OrderBy(s => GetStatusPriority(s.Status))
                .ThenByDescending(s => s.StartDate)
                .FirstOrDefault();

            if (subscription != null)
            {
                result[tenantId] = subscription.Status.ToString();
            }
        }

        return result;
    }

    /// <summary>
    /// Priority ordering for selecting the "most relevant" subscription.
    /// Lower number = higher priority.
    /// </summary>
    private static int GetStatusPriority(SubscriptionStatus status) =>
        status switch
        {
            SubscriptionStatus.Active => 0,
            SubscriptionStatus.Trialing => 1,
            SubscriptionStatus.PastDue => 2,
            SubscriptionStatus.PendingPayment => 3,
            SubscriptionStatus.Suspended => 4,
            SubscriptionStatus.Canceled => 5,
            SubscriptionStatus.Expired => 6,
            _ => 99,
        };
}
