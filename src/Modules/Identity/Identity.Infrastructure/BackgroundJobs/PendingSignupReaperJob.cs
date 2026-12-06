using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.BackgroundJobs;

/// <summary>
/// Reaper job for stale pending/awaiting-payment signup sessions.
///
/// Responsibilities:
///   1. Find AwaitingPayment sessions older than PendingTtlHours.
///   2. For each stale session:
///      a. If the Stripe Checkout Session is NOT yet available to check (no ActiveCheckoutSessionId),
///         mark session as Failed and soft-delete the tenant (orphan cleanup).
///      b. If there is an ActiveCheckoutSessionId, we defer to the
///         SignupReconciliationSweepJob (Entitlements) which checks Stripe status.
///         This job does NOT delete sessions with a Stripe session ID — the sweep job
///         verifies Stripe state first and raises a ReaperSkippedPaidSignup OperationalAlert
///         if Stripe shows the payment as complete (R8).
///   3. Find Pending sessions (no Stripe session yet) older than OrphanTtlHours and clean them up.
///
/// Schedule: hourly.
/// Config: Signup:PendingTtlHours (default 24), Signup:OrphanTtlHours (default 1).
/// </summary>
[JobOwnership("Identity")]
public class PendingSignupReaperJob(
    ISignupSessionRepository sessions,
    ITenantRepository tenantRepository,
    IUnitOfWork unitOfWork,
    IConfiguration configuration,
    ILogger<PendingSignupReaperJob> logger,
    IRlsElevationScope? rlsElevation = null
) : IAutoRegisteredJob
{
    /// <inheritdoc />
    public string JobId => "identity-pending-signup-reaper";

    /// <inheritdoc />
    public string CronExpression => "30 * * * *"; // :30 of each hour (offset from cleanup at :00)

    /// <inheritdoc />
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var rlsScope =
            rlsElevation?.Begin(
                RlsElevationReason.BackgroundJob,
                "PendingSignupReaperJob.Execute"
            )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.BackgroundJob,
                "PendingSignupReaperJob.Execute"
            );
        var pendingTtlHours = configuration.GetValue<int>("Signup:PendingTtlHours", 24);
        var orphanTtlHours = configuration.GetValue<int>("Signup:OrphanTtlHours", 1);

        var pendingCutoff = DateTime.UtcNow.AddHours(-pendingTtlHours);
        var orphanCutoff = DateTime.UtcNow.AddHours(-orphanTtlHours);

        // ── 1. Stale AwaitingPayment sessions ──
        var stale = await sessions.GetStaleAwaitingPaymentAsync(pendingCutoff, ct);

        var reaperFailed = 0;
        var reaperDeferred = 0;

        foreach (var session in stale)
        {
            // If no ActiveCheckoutSessionId — this is an orphan; no Stripe session was ever created.
            // Safe to mark Failed and release the tenant.
            if (string.IsNullOrEmpty(session.ActiveCheckoutSessionId))
            {
                await MarkFailedAndCleanupTenant(
                    session,
                    "No Stripe checkout session was created.",
                    ct
                );
                reaperFailed++;
                continue;
            }

            // If there IS an ActiveCheckoutSessionId — defer to the sweep job.
            // The sweep job checks Stripe status and handles compensation safely (R8).
            logger.LogDebug(
                "PendingSignupReaperJob: session {SessionId} has ActiveCheckoutSessionId — deferring to sweep job",
                session.Id
            );
            reaperDeferred++;
        }

        // ── 2. Orphan Pending sessions (no Stripe session created within OrphanTtlHours) ──
        // These are sessions where initial tenant creation completed but payment session creation failed or timed out.
        var orphans = (
            await sessions.GetStaleByStatusAsync(SignupSessionStatus.Pending, orphanCutoff, ct)
        )
            .Where(s => string.IsNullOrEmpty(s.ActiveCheckoutSessionId))
            .ToList();

        var orphansCleaned = 0;
        foreach (var orphan in orphans)
        {
            await MarkFailedAndCleanupTenant(
                orphan,
                "Phase 2 never completed — orphaned session.",
                ct
            );
            orphansCleaned++;
        }

        // ── 3. Stale Failed sessions (Locked Billing Wall cleanup after 48 hours) ──
        var reclamationTtlHours = configuration.GetValue<int>("Signup:ReclamationTtlHours", 48);
        var reclamationCutoff = DateTime.UtcNow.AddHours(-reclamationTtlHours);

        var staleFailed = await sessions.GetStaleByStatusAsync(
            SignupSessionStatus.Failed,
            reclamationCutoff,
            ct
        );

        var reapedFailed = 0;
        foreach (var session in staleFailed)
        {
            await MarkFailedAndCleanupTenant(
                session,
                $"Failed signup session exceeded {reclamationTtlHours}-hour reclamation TTL.",
                ct
            );
            reapedFailed++;
        }

        if (reaperFailed > 0 || reaperDeferred > 0 || orphansCleaned > 0 || reapedFailed > 0)
        {
            logger.LogInformation(
                "PendingSignupReaperJob: failed={Failed}, deferred={Deferred}, orphans={Orphans}, reapedFailed={ReapedFailed}",
                reaperFailed,
                reaperDeferred,
                orphansCleaned,
                reapedFailed
            );
        }
    }

    private async Task MarkFailedAndCleanupTenant(
        SignupSession session,
        string reason,
        CancellationToken ct
    )
    {
        session.Status = SignupSessionStatus.Failed;
        await sessions.UpdateAsync(session, ct);

        if (session.TenantId.HasValue)
        {
            var tenant = await tenantRepository.GetByIdAsync(session.TenantId.Value, ct);
            if (tenant != null && !tenant.IsDeleted)
            {
                tenantRepository.Delete(tenant);
                logger.LogInformation(
                    "PendingSignupReaperJob: soft-deleted orphan tenant {TenantId}. Reason: {Reason}",
                    session.TenantId.Value,
                    reason
                );
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}
