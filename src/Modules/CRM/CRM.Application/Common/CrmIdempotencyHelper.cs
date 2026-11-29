using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Domain.Entities;

namespace CRM.Application.Common;

/// <summary>
/// Shared helper for CRM durable idempotency receipt hashing, snapshot serialization,
/// constant-time payload comparison, and concurrent DbUpdateException race recovery (ADR-039).
/// </summary>
public static class CrmIdempotencyHelper
{
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    public static string ComputeSha256(string input) => IdempotencyFingerprint.ComputeSha256(input);

    public static bool HashesMatch(string? storedHash, string? incomingHash) =>
        IdempotencyFingerprint.HashesMatch(storedHash, incomingHash);

    public static string SerializeSnapshot<T>(T responseDto) =>
        JsonSerializer.Serialize(responseDto, SnapshotJsonOptions);

    public static T? TryDeserializeSnapshot<T>(string? payloadJson)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
            return null;

        try
        {
            return JsonSerializer.Deserialize<T>(payloadJson, SnapshotJsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static Error PayloadMismatchError() =>
        Error.Conflict(
            "CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH",
            "An idempotency key collision with mismatched payload was detected."
        );

    public static Error InProgressConflictError() =>
        Error.Conflict(
            "CRM_IDEMPOTENCY_IN_PROGRESS",
            "An operation with the same Idempotency-Key is currently in progress."
        );

    /// <summary>
    /// Commits the unit of work and recovers from a concurrent unique-constraint race on <see cref="CrmIdempotencyReceipt"/>.
    /// Returns <c>null</c> when the primary save succeeded; returns the winning <see cref="CrmIdempotencyReceipt"/>
    /// (or an <see cref="Error"/> on payload mismatch / in-progress conflict) when a concurrent writer won the race.
    /// </summary>
    public static async Task<(
        bool SavedPrimary,
        CrmIdempotencyReceipt? WinningReceipt,
        Error? RaceError
    )> SaveWithRaceRecoveryAsync(
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore? idempotencyStore,
        Guid tenantId,
        string operationKey,
        string keyHash,
        string payloadHash,
        CancellationToken ct
    )
    {
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return (true, null, null);
        }
        catch (Exception ex)
            when (idempotencyStore is not null
                && !string.IsNullOrEmpty(keyHash)
                && ex.GetType().Name.Contains("DbUpdate", StringComparison.Ordinal)
            )
        {
            idempotencyStore.DiscardTrackedChangesAfterFailedSave();

            var winningReceipt = await idempotencyStore.GetReceiptAsync(
                tenantId,
                operationKey,
                keyHash,
                ct
            );
            if (winningReceipt is null)
                return (false, null, InProgressConflictError());

            if (!HashesMatch(winningReceipt.PayloadHash, payloadHash))
                return (false, null, PayloadMismatchError());

            return (false, winningReceipt, null);
        }
    }

    /// <summary>
    /// Represents the outcome of an idempotent save with concurrent race recovery.
    /// </summary>
    public readonly record struct RaceRecoveryOutcome<T>(bool HasValue, Result<T> Value);

    /// <summary>
    /// Overload of <see cref="SaveWithRaceRecoveryAsync"/> that directly invokes a typed replay builder when a concurrent writer won the race.
    /// Returns <c>HasValue = false</c> when the primary save succeeded.
    /// </summary>
    public static async Task<RaceRecoveryOutcome<TResponse>> SaveWithRaceRecoveryAsync<TResponse>(
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore? idempotencyStore,
        Guid tenantId,
        string operationKey,
        string keyHash,
        string payloadHash,
        Func<CrmIdempotencyReceipt, Task<Result<TResponse>>> replayBuilder,
        CancellationToken ct
    )
    {
        var (savedPrimary, winningReceipt, raceError) = await SaveWithRaceRecoveryAsync(
            unitOfWork,
            idempotencyStore,
            tenantId,
            operationKey,
            keyHash,
            payloadHash,
            ct
        );

        if (savedPrimary)
            return new RaceRecoveryOutcome<TResponse>(false, default!);

        if (raceError is not null)
            return new RaceRecoveryOutcome<TResponse>(true, raceError);

        if (winningReceipt is not null)
            return new RaceRecoveryOutcome<TResponse>(true, await replayBuilder(winningReceipt));

        return new RaceRecoveryOutcome<TResponse>(true, InProgressConflictError());
    }
}
