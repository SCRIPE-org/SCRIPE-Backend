using Core.Application.Abstractions.Payment;
using Core.Domain.Enums;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Recovery guard for direct pre-registration checkout sessions.
/// Detects abandoned, paid-but-unprovisioned, and stuck-processing sessions.
/// </summary>
public sealed class PendingSignupSessionRecoveryJob(
    IPendingSignupSessionRepository pendingSessions,
    IPaymentGatewayResolver gatewayResolver,
    IServiceProvider serviceProvider,
    IEntitlementsUnitOfWork unitOfWork,
    ILogger<PendingSignupSessionRecoveryJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "entitlements-pending-signup-session-recovery";
    public string CronExpression => "*/15 * * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var awaitingReadBack = await pendingSessions.GetAwaitingCheckoutReadBackAsync(
            DateTime.UtcNow.AddMinutes(-10),
            take: 100,
            ct
        );
        var expired = await pendingSessions.GetExpiredAsync(ct);
        var recoveryPending = await pendingSessions.GetRecoveryPendingAsync(
            DateTime.UtcNow.AddMinutes(-15),
            take: 100,
            ct
        );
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

            if (
                string.Equals(gatewayInfo.Status, "complete", StringComparison.OrdinalIgnoreCase)
                && IsPaid(gatewayInfo.PaymentStatus)
            )
            {
                paidDetected++;
                var directRecovery =
                    serviceProvider.GetRequiredService<IDirectSignupCheckoutRecoveryService>();
                var result = await directRecovery.RecoverPaidSessionAsync(
                    session,
                    gatewayInfo,
                    retryProcessingWithoutTenant: false,
                    ct
                );
                if (result.IsFailure)
                    recoveryFailed++;
                else if (
                    string.Equals(session.Status, "Completed", StringComparison.OrdinalIgnoreCase)
                )
                    recovered++;
            }
            else if (
                string.Equals(gatewayInfo.Status, "expired", StringComparison.OrdinalIgnoreCase)
            )
            {
                session.Status = "Expired";
                session.Notes = "Gateway checkout session expired before payment completion.";
                pendingSessions.Update(session);
                expiredCount++;
            }
        }

        foreach (var session in expired)
        {
            var gatewayInfo = await TryReadGatewaySessionAsync(session, ct);
            if (gatewayInfo is null)
            {
                session.Status = "RecoveryPending";
                session.Notes =
                    "Gateway read-back unavailable after local expiry; retrying before terminal expiry.";
                pendingSessions.Update(session);
                recoveryFailed++;
                continue;
            }

            if (
                string.Equals(gatewayInfo.Status, "complete", StringComparison.OrdinalIgnoreCase)
                && IsPaid(gatewayInfo.PaymentStatus)
            )
            {
                paidDetected++;
                var directRecovery =
                    serviceProvider.GetRequiredService<IDirectSignupCheckoutRecoveryService>();
                var result = await directRecovery.RecoverPaidSessionAsync(
                    session,
                    gatewayInfo,
                    retryProcessingWithoutTenant: false,
                    ct
                );
                if (result.IsFailure)
                    recoveryFailed++;
                else if (
                    string.Equals(session.Status, "Completed", StringComparison.OrdinalIgnoreCase)
                )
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

        foreach (var session in recoveryPending)
        {
            var gatewayInfo = await TryReadGatewaySessionAsync(session, ct);
            if (gatewayInfo is null)
            {
                session.Notes =
                    "Gateway read-back unavailable during recovery retry; will retry later.";
                pendingSessions.Update(session);
                recoveryFailed++;
                continue;
            }

            if (
                string.Equals(gatewayInfo.Status, "complete", StringComparison.OrdinalIgnoreCase)
                && IsPaid(gatewayInfo.PaymentStatus)
            )
            {
                paidDetected++;
                var directRecovery =
                    serviceProvider.GetRequiredService<IDirectSignupCheckoutRecoveryService>();
                var result = await directRecovery.RecoverPaidSessionAsync(
                    session,
                    gatewayInfo,
                    retryProcessingWithoutTenant: true,
                    ct
                );
                if (result.IsFailure)
                    recoveryFailed++;
                else if (
                    string.Equals(session.Status, "Completed", StringComparison.OrdinalIgnoreCase)
                )
                    recovered++;
            }
            else if (
                string.Equals(gatewayInfo.Status, "expired", StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    gatewayInfo.PaymentStatus,
                    "unpaid",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                session.Status = "Expired";
                session.Notes = "Gateway confirmed checkout was not paid during recovery retry.";
                pendingSessions.Update(session);
                expiredCount++;
            }
        }

        var staleProcessing = await pendingSessions.GetStaleProcessingAsync(
            DateTime.UtcNow.AddHours(-1),
            ct
        );

        foreach (var session in staleProcessing)
        {
            var gatewayInfo = await TryReadGatewaySessionAsync(session, ct);
            if (gatewayInfo is null)
            {
                session.Notes =
                    "Gateway read-back unavailable for stale Processing session; retrying.";
                pendingSessions.Update(session);
                recoveryFailed++;
                continue;
            }

            if (
                string.Equals(gatewayInfo.Status, "complete", StringComparison.OrdinalIgnoreCase)
                && IsPaid(gatewayInfo.PaymentStatus)
            )
            {
                paidDetected++;
                var directRecovery =
                    serviceProvider.GetRequiredService<IDirectSignupCheckoutRecoveryService>();
                var result = await directRecovery.RecoverPaidSessionAsync(
                    session,
                    gatewayInfo,
                    retryProcessingWithoutTenant: true,
                    ct
                );
                if (result.IsFailure)
                    recoveryFailed++;
                else if (
                    string.Equals(session.Status, "Completed", StringComparison.OrdinalIgnoreCase)
                )
                    recovered++;
            }
            else
            {
                session.Status = "Failed";
                session.Notes =
                    "Processing exceeded recovery window after payment; manual review required.";
                pendingSessions.Update(session);
            }
        }

        if (
            awaitingReadBack.Count > 0
            || expired.Count > 0
            || recoveryPending.Count > 0
            || staleProcessing.Count > 0
        )
        {
            await unitOfWork.SaveChangesAsync(ct);
        }

        if (paidDetected > 0 || recoveryPending.Count > 0 || staleProcessing.Count > 0)
        {
            logger.LogCritical(
                "Pending signup session recovery found payment-risk cases. ReadBackChecked={ReadBackChecked}, PaidDetected={PaidDetected}, AutoRecovered={Recovered}, RecoveryFailed={RecoveryFailed}, RecoveryPending={RecoveryPending}, StaleProcessing={StaleProcessing}",
                readBackChecked,
                paidDetected,
                recovered,
                recoveryFailed,
                recoveryPending.Count,
                staleProcessing.Count
            );
        }

        logger.LogInformation(
            "Pending signup session recovery complete. ReadBackChecked={ReadBackChecked}, Expired={Expired}, PaidDetected={PaidDetected}, AutoRecovered={Recovered}, RecoveryFailed={RecoveryFailed}, RecoveryPending={RecoveryPending}, StaleProcessing={StaleProcessing}",
            readBackChecked,
            expiredCount,
            paidDetected,
            recovered,
            recoveryFailed,
            recoveryPending.Count,
            staleProcessing.Count
        );
    }

    private async Task<GatewayCheckoutSessionInfo?> TryReadGatewaySessionAsync(
        PendingSignupSession session,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(session.SessionId))
            return null;

        try
        {
            var gatewayType = Enum.TryParse<PaymentGatewayType>(
                session.PaymentGateway,
                ignoreCase: true,
                out var parsedGateway
            )
                ? parsedGateway
                : PaymentGatewayType.Stripe;

            var gateway = gatewayResolver.Resolve(gatewayType);
            var gatewayInfo = await gateway.GetCheckoutSessionAsync(session.SessionId, ct);
            return NormalizeForPendingSession(session, gatewayType, gatewayInfo);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Failed to read gateway checkout session during pending signup recovery. PendingSessionId={PendingSessionId}, Gateway={Gateway}, GatewaySessionId={GatewaySessionId}",
                session.Id,
                session.PaymentGateway,
                session.SessionId
            );
            return null;
        }
    }

    private GatewayCheckoutSessionInfo? NormalizeForPendingSession(
        PendingSignupSession session,
        PaymentGatewayType gatewayType,
        GatewayCheckoutSessionInfo? gatewayInfo
    )
    {
        if (gatewayInfo is null || gatewayType != PaymentGatewayType.Paymob)
            return gatewayInfo;

        var metadata = new Dictionary<string, string>(gatewayInfo.Metadata, StringComparer.Ordinal);
        if (
            !metadata.TryGetValue("merchant_order_id", out var merchantOrderId)
            || string.IsNullOrWhiteSpace(merchantOrderId)
        )
        {
            logger.LogWarning(
                "Paymob read-back missing merchant order reference; pending signup recovery left retryable. PendingSessionId={PendingSessionId}, PaymobOrderId={PaymobOrderId}",
                session.Id,
                gatewayInfo.SessionId
            );
            return null;
        }

        if (!string.Equals(merchantOrderId, session.Id.ToString(), StringComparison.Ordinal))
        {
            logger.LogCritical(
                "Paymob read-back merchant order mismatch; blocking automatic pending signup recovery. PendingSessionId={PendingSessionId}, PaymobOrderId={PaymobOrderId}",
                session.Id,
                gatewayInfo.SessionId
            );
            return null;
        }

        metadata.TryAdd("payment_gateway", PaymentGatewayType.Paymob.ToString());
        metadata.TryAdd("checkoutFlow", "direct_signup");
        metadata.TryAdd("pendingSessionId", session.Id.ToString());
        metadata.TryAdd("editionId", session.EditionId);
        metadata.TryAdd("billingCycle", session.BillingCycle);
        metadata.TryAdd("currency", session.Currency);
        metadata.TryAdd("gateway_checkout_session_id", gatewayInfo.SessionId);
        metadata.TryAdd(
            "gateway_subscription_id",
            gatewayInfo.GatewaySubscriptionId ?? gatewayInfo.SessionId
        );
        metadata.TryAdd(
            "gateway_payment_intent_id",
            gatewayInfo.GatewayPaymentIntentId ?? string.Empty
        );

        return gatewayInfo with
        {
            Metadata = metadata,
        };
    }

    private static bool IsPaid(string? paymentStatus) =>
        string.Equals(paymentStatus, "paid", StringComparison.OrdinalIgnoreCase)
        || string.Equals(paymentStatus, "no_payment_required", StringComparison.OrdinalIgnoreCase);
}
