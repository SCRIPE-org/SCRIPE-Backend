using Core.Application.Abstractions.Payment;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Recovery guard for direct pre-registration checkout sessions.
/// Detects abandoned, paid-but-unprovisioned, and stuck-processing sessions.
/// </summary>
public sealed class PendingSignupSessionRecoveryJob(
    IPendingSignupSessionRepository pendingSessions,
    IPaymentGateway paymentGateway,
    IServiceProvider serviceProvider,
    IEntitlementsUnitOfWork unitOfWork,
    ILogger<PendingSignupSessionRecoveryJob> logger) : IAutoRegisteredJob
{
    public string JobId => "entitlements-pending-signup-session-recovery";
    public string CronExpression => "*/15 * * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var awaitingReadBack = await pendingSessions.GetAwaitingCheckoutReadBackAsync(
            DateTime.UtcNow.AddMinutes(-10),
            take: 100,
            ct);
        var expired = await pendingSessions.GetExpiredAsync(ct);
        var paidDetected = 0;
        var recovered = 0;
        var recoveryFailed = 0;
        var expiredCount = 0;
        var readBackChecked = 0;

        foreach (var session in awaitingReadBack)
        {
            readBackChecked++;
            var gatewayInfo = await TryReadGatewaySessionAsync(session, ct);
            if (gatewayInfo is null)
                continue;

            if (string.Equals(gatewayInfo.Status, "complete", StringComparison.OrdinalIgnoreCase) &&
                IsPaid(gatewayInfo.PaymentStatus))
            {
                paidDetected++;
                var directRecovery = serviceProvider.GetRequiredService<IDirectSignupCheckoutRecoveryService>();
                var result = await directRecovery.RecoverPaidSessionAsync(
                    session,
                    gatewayInfo,
                    retryProcessingWithoutTenant: false,
                    ct);
                if (result.IsFailure)
                    recoveryFailed++;
                else if (string.Equals(session.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                    recovered++;
            }
            else if (string.Equals(gatewayInfo.Status, "expired", StringComparison.OrdinalIgnoreCase))
            {
                session.Status = "Expired";
                session.Notes = "Stripe checkout session expired before payment completion.";
                pendingSessions.Update(session);
                expiredCount++;
            }
        }

        foreach (var session in expired)
        {
            var gatewayInfo = await TryReadGatewaySessionAsync(session, ct);
            if (gatewayInfo is not null &&
                string.Equals(gatewayInfo.Status, "complete", StringComparison.OrdinalIgnoreCase) &&
                IsPaid(gatewayInfo.PaymentStatus))
            {
                paidDetected++;
                var directRecovery = serviceProvider.GetRequiredService<IDirectSignupCheckoutRecoveryService>();
                var result = await directRecovery.RecoverPaidSessionAsync(
                    session,
                    gatewayInfo,
                    retryProcessingWithoutTenant: false,
                    ct);
                if (result.IsFailure)
                    recoveryFailed++;
                else if (string.Equals(session.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                    recovered++;
            }
            else
            {
                session.Status = "Expired";
                session.Notes = "Checkout expired before payment completion.";
                expiredCount++;
            }

            pendingSessions.Update(session);
        }

        var staleProcessing = await pendingSessions.GetStaleProcessingAsync(
            DateTime.UtcNow.AddHours(-1),
            ct);

        foreach (var session in staleProcessing)
        {
            var gatewayInfo = await TryReadGatewaySessionAsync(session, ct);
            if (gatewayInfo is not null &&
                string.Equals(gatewayInfo.Status, "complete", StringComparison.OrdinalIgnoreCase) &&
                IsPaid(gatewayInfo.PaymentStatus))
            {
                paidDetected++;
                var directRecovery = serviceProvider.GetRequiredService<IDirectSignupCheckoutRecoveryService>();
                var result = await directRecovery.RecoverPaidSessionAsync(
                    session,
                    gatewayInfo,
                    retryProcessingWithoutTenant: true,
                    ct);
                if (result.IsFailure)
                    recoveryFailed++;
                else if (string.Equals(session.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                    recovered++;
            }
            else
            {
                session.Status = "Failed";
                session.Notes = "Processing exceeded recovery window after payment; manual review required.";
                pendingSessions.Update(session);
            }
        }

        if (awaitingReadBack.Count > 0 || expired.Count > 0 || staleProcessing.Count > 0)
        {
            await unitOfWork.SaveChangesAsync(ct);
        }

        if (paidDetected > 0 || staleProcessing.Count > 0)
        {
            logger.LogCritical(
                "Pending signup session recovery found payment-risk cases. ReadBackChecked={ReadBackChecked}, PaidDetected={PaidDetected}, AutoRecovered={Recovered}, RecoveryFailed={RecoveryFailed}, StaleProcessing={StaleProcessing}",
                readBackChecked, paidDetected, recovered, recoveryFailed, staleProcessing.Count);
        }

        logger.LogInformation(
            "Pending signup session recovery complete. ReadBackChecked={ReadBackChecked}, Expired={Expired}, PaidDetected={PaidDetected}, AutoRecovered={Recovered}, RecoveryFailed={RecoveryFailed}, StaleProcessing={StaleProcessing}",
            readBackChecked, expiredCount, paidDetected, recovered, recoveryFailed, staleProcessing.Count);
    }

    private async Task<GatewayCheckoutSessionInfo?> TryReadGatewaySessionAsync(
        PendingSignupSession session,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(session.SessionId))
            return null;

        try
        {
            return await paymentGateway.GetCheckoutSessionAsync(session.SessionId, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Failed to read Stripe checkout session during pending signup recovery. PendingSessionId={PendingSessionId}, StripeSessionId={StripeSessionId}",
                session.Id, session.SessionId);
            return null;
        }
    }

    private static bool IsPaid(string? paymentStatus) =>
        string.Equals(paymentStatus, "paid", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(paymentStatus, "no_payment_required", StringComparison.OrdinalIgnoreCase);
}
