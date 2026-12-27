using Core.Application.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Entitlements-specific soft-delete cleanup job.
/// Preserves all internal editions (<see cref="EditionScope.Internal"/>), their configuration rows,
/// and all records belonging to internal company tenants across the retention sweep.
///
/// All configuration is shared via SoftDeleteCleanupOptions ("BackgroundJobs:SoftDeleteCleanup").
/// Runs daily at 3:00 AM by default.
/// </summary>
[JobOwnership("Entitlements")]
public class EntitlementsSoftDeleteCleanupJob : SoftDeleteCleanupJob<EntitlementsDbContext>
{
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    /// <summary>
    /// Initializes a new instance of <see cref="EntitlementsSoftDeleteCleanupJob"/>.
    /// </summary>
    public EntitlementsSoftDeleteCleanupJob(
        EntitlementsDbContext context,
        IOptions<SoftDeleteCleanupOptions> options,
        ILogger<EntitlementsSoftDeleteCleanupJob> logger,
        ITenantInfoResolver? tenantInfoResolver = null
    )
        : base(context, options, logger)
    {
        _tenantInfoResolver = tenantInfoResolver;
    }

    /// <inheritdoc />
    public override string JobId => "entitlements-soft-delete-cleanup";

    private async Task<Guid[]> GetInternalTenantIdArrayAsync(CancellationToken ct)
    {
        var ids = new HashSet<Guid>();
        if (_tenantInfoResolver is not null)
        {
            var resolved = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
            foreach (var id in resolved)
                ids.Add(id);
        }

        var internalEditionIds = await Context
            .Editions.IgnoreQueryFilters()
            .Where(e => e.Scope == EditionScope.Internal)
            .Select(e => e.Id)
            .ToListAsync(ct);
        if (internalEditionIds.Count > 0)
        {
            var dbInternalTenantIds = await Context
                .TenantSubscriptions.IgnoreQueryFilters()
                .Where(s => internalEditionIds.Contains(s.EditionId))
                .Select(s => s.TenantId)
                .ToListAsync(ct);
            foreach (var id in dbInternalTenantIds)
                ids.Add(id);
        }

        return [.. ids];
    }

    /// <inheritdoc />
    protected override async Task<IQueryable<TEntity>> ApplyPurgeExclusionsAsync<TEntity>(
        IQueryable<TEntity> query,
        CancellationToken ct
    )
    {
        var internalIds = await GetInternalTenantIdArrayAsync(ct);

        if (query is IQueryable<Edition> editionQ)
            return (IQueryable<TEntity>)editionQ.Where(e => e.Scope != EditionScope.Internal);

        if (query is IQueryable<EditionFeature> efQ)
            return (IQueryable<TEntity>)
                efQ.Where(ef =>
                    !Context
                        .Editions.IgnoreQueryFilters()
                        .Any(e => e.Id == ef.EditionId && e.Scope == EditionScope.Internal)
                );

        if (query is IQueryable<EditionPrice> epQ)
            return (IQueryable<TEntity>)
                epQ.Where(ep =>
                    !Context
                        .Editions.IgnoreQueryFilters()
                        .Any(e => e.Id == ep.EditionId && e.Scope == EditionScope.Internal)
                );

        if (query is IQueryable<EditionVersion> evQ)
            return (IQueryable<TEntity>)
                evQ.Where(ev =>
                    !Context
                        .Editions.IgnoreQueryFilters()
                        .Any(e => e.Id == ev.EditionId && e.Scope == EditionScope.Internal)
                );

        if (query is IQueryable<EditionPromotion> promoQ)
            return (IQueryable<TEntity>)
                promoQ.Where(p =>
                    !Context
                        .Editions.IgnoreQueryFilters()
                        .Any(e => e.Id == p.EditionId && e.Scope == EditionScope.Internal)
                );

        if (query is IQueryable<TenantSubscription> subQ)
            return (IQueryable<TEntity>)
                subQ.Where(s =>
                    !internalIds.Contains(s.TenantId)
                    && !Context
                        .Editions.IgnoreQueryFilters()
                        .Any(e => e.Id == s.EditionId && e.Scope == EditionScope.Internal)
                );

        if (query is IQueryable<InvoiceLineItem> iliQ)
            return (IQueryable<TEntity>)
                iliQ.Where(li =>
                    !Context
                        .Invoices.IgnoreQueryFilters()
                        .Any(i => i.Id == li.InvoiceId && internalIds.Contains(i.TenantId))
                );

        if (query is IQueryable<OverrideCostAdjustment> ocaQ)
            return (IQueryable<TEntity>)
                ocaQ.Where(o =>
                    !Context
                        .TenantFeatureOverrides.IgnoreQueryFilters()
                        .Any(fo => fo.Id == o.OverrideId && internalIds.Contains(fo.TenantId))
                );

        if (query is IQueryable<TenantFeatureOverride> tfoQ)
            return (IQueryable<TEntity>)tfoQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<TrialSnapshot> tsQ)
            return (IQueryable<TEntity>)tsQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<QuotaCounter> qcQ)
            return (IQueryable<TEntity>)qcQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<QuotaReservationLease> qrlQ)
            return (IQueryable<TEntity>)
                qrlQ.Where(x => !x.TenantId.HasValue || !internalIds.Contains(x.TenantId.Value));
        if (query is IQueryable<TrialNotification> tnQ)
            return (IQueryable<TEntity>)tnQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<Invoice> invQ)
            return (IQueryable<TEntity>)invQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<PaymentTransaction> ptQ)
            return (IQueryable<TEntity>)ptQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<DunningNotification> dnQ)
            return (IQueryable<TEntity>)dnQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<PromotionRedemption> prQ)
            return (IQueryable<TEntity>)prQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<TenantStripeAccount> tsaQ)
            return (IQueryable<TEntity>)tsaQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<TenantPaymentGateway> tpgQ)
            return (IQueryable<TEntity>)tpgQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<PlatformCommission> pcQ)
            return (IQueryable<TEntity>)pcQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<CommissionLedgerEntry> cleQ)
            return (IQueryable<TEntity>)cleQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<CommissionInvoice> ciQ)
            return (IQueryable<TEntity>)ciQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<CommissionChargeAttempt> ccaQ)
            return (IQueryable<TEntity>)ccaQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<RecurringBillingAttempt> rbaQ)
            return (IQueryable<TEntity>)rbaQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<AnalyticsSnapshot> asQ)
            return (IQueryable<TEntity>)asQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<TenantFeatureDefinition> tfdQ)
            return (IQueryable<TEntity>)tfdQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<TenantPlan> tpQ)
            return (IQueryable<TEntity>)tpQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<TenantPlanPromotion> tppQ)
            return (IQueryable<TEntity>)tppQ.Where(x => !internalIds.Contains(x.TenantId));
        if (query is IQueryable<CustomerAccountSubscription> usQ)
            return (IQueryable<TEntity>)usQ.Where(x => !internalIds.Contains(x.TenantId));

        if (query is IQueryable<TenantPlanFeature> tpfQ)
            return (IQueryable<TEntity>)
                tpfQ.Where(x =>
                    !Context
                        .TenantPlans.IgnoreQueryFilters()
                        .Any(tp => tp.Id == x.TenantPlanId && internalIds.Contains(tp.TenantId))
                );
        if (query is IQueryable<TenantPlanPrice> tpp2Q)
            return (IQueryable<TEntity>)
                tpp2Q.Where(x =>
                    !Context
                        .TenantPlans.IgnoreQueryFilters()
                        .Any(tp => tp.Id == x.TenantPlanId && internalIds.Contains(tp.TenantId))
                );
        if (query is IQueryable<TenantPlanVersion> tpvQ)
            return (IQueryable<TEntity>)
                tpvQ.Where(x =>
                    !Context
                        .TenantPlans.IgnoreQueryFilters()
                        .Any(tp => tp.Id == x.TenantPlanId && internalIds.Contains(tp.TenantId))
                );

        return query;
    }

    // FK cleanup order is auto-resolved by BuildFkSafeOrder() from EF Core model metadata
}
