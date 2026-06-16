using Core.Application.Abstractions.Payment;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Recovery guard for direct pre-registration checkout sessions.
/// Detects abandoned, paid-but-unprovisioned, and stuck-processing sessions.
/// </summary>
public sealed class PendingSignupSessionRecoveryJob(
    IPendingSignupSessionRepository pendingSessions,
    IPaymentGateway paymentGateway,
    IEntitlementsUnitOfWork unitOfWork,
    ILogger<PendingSignupSessionRecoveryJob> logger) : IAutoRegisteredJob
{
    public string JobId => "entitlements-pending-signup-session-recovery";
    public string CronExpression => "*/15 * * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var expired = await pendingSessions.GetExpiredAsync(ct);
        var paidDetected = 0;
        var expiredCount = 0;

        foreach (var session in expired)
        {
            var gatewayInfo = await TryReadGatewaySessionAsync(session, ct);
            if (gatewayInfo is not null &&
                string.Equals(gatewayInfo.Status, "complete", StringComparison.OrdinalIgnoreCase) &&
                IsPaid(gatewayInfo.PaymentStatus))
            {
                session.Status = "Processing";
                session.Notes = "Paid checkout detected by recovery job; webhook replay or manual fulfillment required.";
                paidDetected++;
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
            session.Status = "Failed";
            session.Notes = "Processing exceeded recovery window after payment; manual review required.";
            pendingSessions.Update(session);
        }

        if (expired.Count > 0 || staleProcessing.Count > 0)
        {
            await unitOfWork.SaveChangesAsync(ct);
        }

        if (paidDetected > 0 || staleProcessing.Count > 0)
        {
            logger.LogCritical(
                "Pending signup session recovery found payment-risk cases. PaidDetected={PaidDetected}, StaleProcessing={StaleProcessing}",
                paidDetected, staleProcessing.Count);
        }

        logger.LogInformation(
            "Pending signup session recovery complete. Expired={Expired}, PaidDetected={PaidDetected}, StaleProcessing={StaleProcessing}",
            expiredCount, paidDetected, staleProcessing.Count);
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
