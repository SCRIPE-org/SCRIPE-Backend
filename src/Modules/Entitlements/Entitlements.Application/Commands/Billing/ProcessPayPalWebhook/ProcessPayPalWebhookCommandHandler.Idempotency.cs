using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Idempotency;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;

public sealed partial class ProcessPayPalWebhookCommandHandler
{
    private async Task<bool> IsDuplicateEventAsync(
        string eventId,
        string eventKeyHash,
        IDurableIdempotencyReceiptStore? receiptStore,
        ICacheService? cache,
        CancellationToken ct
    )
    {
        if (await _orchestrator.IsTransactionAlreadyProcessedAsync(eventId, ct))
            return true;

        if (
            receiptStore is not null
            && await receiptStore.GetReceiptAsync(
                PlatformTenantScope,
                IdempotencyOperationName,
                eventKeyHash,
                ct
            )
                is not null
        )
        {
            _logger.LogInformation(
                "Duplicate PayPal webhook skipped via durable receipt. EventId={EventId}",
                eventId
            );
            return true;
        }

        if (cache is not null && await cache.ExistsAsync($"paypal:webhook:done:{eventKeyHash}", ct))
        {
            _logger.LogInformation(
                "Duplicate PayPal webhook skipped via cache marker. EventId={EventId}",
                eventId
            );
            return true;
        }

        return false;
    }

    private async Task RecordProcessedEventAsync(
        string eventKeyHash,
        IDurableIdempotencyReceiptStore? receiptStore,
        ICacheService? cache,
        CancellationToken ct
    )
    {
        if (cache is not null)
            await cache.SetAsync(
                $"paypal:webhook:done:{eventKeyHash}",
                "Completed",
                IdempotencyConstants.DefaultTtl,
                ct
            );

        if (receiptStore is not null)
        {
            try
            {
                await receiptStore.SaveReceiptAsync(
                    PlatformTenantScope,
                    new PipelineIdempotencyReceipt
                    {
                        KeyHash = eventKeyHash,
                        PayloadHash = eventKeyHash,
                        OperationName = IdempotencyOperationName,
                        ActorScope = PlatformTenantScope,
                        SnapshotJson = null,
                        IsNonReplayableSecret = false,
                        CreatedAtUtc = DateTime.UtcNow,
                    },
                    ct
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Concurrent PayPal durable receipt save ignored for hash {KeyHash}",
                    eventKeyHash
                );
            }
        }
    }

    private static string ComputeEventKeyHash(string eventId) =>
        Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes($"paypal:{eventId.Trim()}"))
        );
}
