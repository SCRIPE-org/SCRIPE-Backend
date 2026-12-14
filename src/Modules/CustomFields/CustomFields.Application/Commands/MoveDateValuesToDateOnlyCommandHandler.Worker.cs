using CustomFields.Application.Abstractions;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Commands;

/// <summary>
/// Partial implementation of <see cref="MoveDateValuesToDateOnlyCommandHandler"/> executing batched database migration loops.
/// </summary>
public sealed partial class MoveDateValuesToDateOnlyCommandHandler
{
    /// <summary>
    /// Migrates DateTime values to DateOnly in the legacy CustomFieldValue table across batched iterations.
    /// </summary>
    /// <param name="dateDefinitionIds">Identifiers of custom fields typed as date.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A tuple indicating the count of successfully moved rows and any per-row failure details.</returns>
    private async Task<(
        int Moved,
        List<DateValueMoveFailureDetail> Failures
    )> MoveCustomFieldValueRowsAsync(HashSet<Guid> dateDefinitionIds, CancellationToken ct)
    {
        var moved = 0;
        var failures = new List<DateValueMoveFailureDetail>();

        if (dateDefinitionIds.Count == 0)
        {
            return (moved, failures);
        }

        // Scoped to this table's pass only to exclude failed records from requerying
        // and allow forward progress without infinite retries.
        var failedIds = new HashSet<Guid>();

        return await MoveTableRowsAsync(
            dateDefinitionIds,
            (scope, excludedIds, token) =>
                scope
                    .ServiceProvider.GetRequiredService<ICustomFieldValueRepository>()
                    .GetDateValueBatchForMigrationIgnoringTenantAsync(
                        dateDefinitionIds,
                        excludedIds,
                        BatchSize,
                        token
                    ),
            static (scope, candidates, token) =>
                scope
                    .ServiceProvider.GetRequiredService<ICustomFieldValueRepository>()
                    .StampDateOnlyConditionallyAsync(candidates, token),
            static row => new DateValueStampCandidate(
                row.Id,
                row.TenantId,
                row.ValueDate!.Value,
                DateOnly.FromDateTime(row.ValueDate!.Value)
            ),
            "CustomFieldValue",
            ct
        );
    }

    /// <summary>
    /// Migrates DateTime values to DateOnly in the typed EntityFieldValue table across batched iterations.
    /// </summary>
    /// <param name="dateVersionIds">Identifiers of field versions typed as date.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A tuple indicating the count of successfully moved rows and any per-row failure details.</returns>
    private async Task<(
        int Moved,
        List<DateValueMoveFailureDetail> Failures
    )> MoveEntityFieldValueRowsAsync(HashSet<Guid> dateVersionIds, CancellationToken ct)
    {
        return await MoveTableRowsAsync(
            dateVersionIds,
            (scope, excludedIds, token) =>
                scope
                    .ServiceProvider.GetRequiredService<IEntityFieldValueRepository>()
                    .GetDateValueBatchForMigrationIgnoringTenantAsync(
                        dateVersionIds,
                        excludedIds,
                        BatchSize,
                        token
                    ),
            static (scope, candidates, token) =>
                scope
                    .ServiceProvider.GetRequiredService<IEntityFieldValueRepository>()
                    .StampDateOnlyConditionallyAsync(candidates, token),
            static row => new DateValueStampCandidate(
                row.Id,
                row.TenantId,
                row.ValueDate!.Value,
                DateOnly.FromDateTime(row.ValueDate!.Value)
            ),
            "EntityFieldValue",
            ct
        );
    }

    private async Task<(
        int Moved,
        List<DateValueMoveFailureDetail> Failures
    )> MoveTableRowsAsync<T>(
        HashSet<Guid> targetIds,
        Func<
            IServiceScope,
            HashSet<Guid>,
            CancellationToken,
            Task<IReadOnlyList<T>>
        > fetchBatchAsync,
        Func<
            IServiceScope,
            IReadOnlyList<DateValueStampCandidate>,
            CancellationToken,
            Task<DateValueStampBatchResult>
        > stampBatchAsync,
        Func<T, DateValueStampCandidate> toCandidate,
        string tableName,
        CancellationToken ct
    )
    {
        var moved = 0;
        var failures = new List<DateValueMoveFailureDetail>();

        if (targetIds.Count == 0)
        {
            return (moved, failures);
        }

        var failedIds = new HashSet<Guid>();

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            // Fresh DI scope per batch for both read and write operations to avoid
            // memory bloat and context lifecycle exhaustion over large data sets.
            using var scope = _scopeFactory.CreateScope();
            var batch = await fetchBatchAsync(scope, failedIds, ct);

            if (batch.Count == 0)
            {
                break;
            }

            var candidates = batch.Select(toCandidate).ToList();

            try
            {
                var outcome = await stampBatchAsync(scope, candidates, ct);
                moved += outcome.MovedCount;

                if (outcome.StaleOrSkippedIds.Count > 0)
                {
                    var tenantById = candidates.ToDictionary(c => c.RowId, c => c.TenantId);
                    foreach (var skippedId in outcome.StaleOrSkippedIds)
                    {
                        tenantById.TryGetValue(skippedId, out var tenantId);
                        failures.Add(
                            new DateValueMoveFailureDetail(
                                skippedId,
                                tenantId,
                                "Skipped because the row was concurrently modified before DateOnly migration ran."
                            )
                        );
                        failedIds.Add(skippedId);
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Date-value move batch of {Count} {Table} rows failed to persist -- recording every row in the batch as failed",
                    candidates.Count,
                    tableName
                );
                foreach (var candidate in candidates)
                {
                    failures.Add(
                        new DateValueMoveFailureDetail(
                            candidate.RowId,
                            candidate.TenantId,
                            ex.GetBaseException().Message
                        )
                    );
                    failedIds.Add(candidate.RowId);
                }
            }
        }

        return (moved, failures);
    }
}
