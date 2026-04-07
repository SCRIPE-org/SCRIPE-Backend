using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Dunning engine — processes past-due invoices and handles subscription
/// grace periods, payment retries, and suspension logic.
/// Runs every 4 hours.
/// </summary>
public class DunningBackgroundJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DunningBackgroundJob> _logger;
    private static readonly TimeSpan Interval = TimeSpan.FromHours(4);

    public DunningBackgroundJob(
        IServiceScopeFactory scopeFactory,
        ILogger<DunningBackgroundJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Dunning engine started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessDunningCycleAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Dunning cycle failed");
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }

    private async Task ProcessDunningCycleAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        var now = DateTime.UtcNow;

        // ── Step 1: Find overdue invoices ──
        var overdueInvoices = await db.Invoices
            .Where(i =>
                i.Status == InvoiceStatus.Finalized &&
                i.DueDate.HasValue &&
                i.DueDate.Value < now)
            .ToListAsync(ct);

        _logger.LogInformation("Found {Count} overdue invoices", overdueInvoices.Count);

        foreach (var invoice in overdueInvoices)
        {
            invoice.Status = InvoiceStatus.Overdue;

            await mediator.Publish(
                new InvoiceOverdueEvent(
                    invoice.TenantId, invoice.Id, invoice.InvoiceNumber,
                    invoice.TotalAmount, invoice.Currency.ToString()), ct);
        }

        // ── Step 2: Handle grace period expiry for platform subscriptions ──
        var expiredGracePeriods = await db.TenantSubscriptions
            .Where(s =>
                s.Status == SubscriptionStatus.Active &&
                s.GracePeriodEndsAt.HasValue &&
                s.GracePeriodEndsAt.Value < now)
            .ToListAsync(ct);

        foreach (var sub in expiredGracePeriods)
        {
            sub.Status = SubscriptionStatus.Suspended;
            _logger.LogWarning(
                "Suspended subscription {SubId} for tenant {TenantId} — grace period expired",
                sub.Id, sub.TenantId);

            await mediator.Publish(
                new PaymentFailedEvent(
                    sub.TenantId, sub.Id.ToString(),
                    "Grace period expired, subscription suspended", 0), ct);
        }

        // ── Step 3: Expire trial user subscriptions ──
        var expiredTrials = await db.UserSubscriptions
            .Where(s =>
                s.Status == SubscriptionStatus.Trialing &&
                s.TrialEndsAt.HasValue &&
                s.TrialEndsAt.Value < now)
            .ToListAsync(ct);

        foreach (var trial in expiredTrials)
        {
            trial.Status = SubscriptionStatus.Expired;
            trial.EndDate = now;

            _logger.LogInformation(
                "Expired trial for user {UserId} on plan {PlanId}",
                trial.UserId, trial.TenantPlanId);
        }

        // ── Step 4: Clean up expired user plan overrides ──
        var expiredOverrides = await db.UserPlanOverrides
            .Where(o => o.ExpiresAt.HasValue && o.ExpiresAt.Value < now)
            .ToListAsync(ct);

        if (expiredOverrides.Count > 0)
        {
            db.UserPlanOverrides.RemoveRange(expiredOverrides);
            _logger.LogInformation("Cleaned up {Count} expired user plan overrides", expiredOverrides.Count);
        }

        await db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Dunning cycle completed: {Overdue} overdue invoices, {Suspended} suspended subs, {Trials} expired trials, {Overrides} expired overrides",
            overdueInvoices.Count, expiredGracePeriods.Count, expiredTrials.Count, expiredOverrides.Count);
    }
}
