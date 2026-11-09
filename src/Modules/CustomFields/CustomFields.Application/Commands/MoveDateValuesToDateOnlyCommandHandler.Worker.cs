using CustomFields.Application.Abstractions;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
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

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            // Fresh DI scope per batch for both read and write operations to avoid
            // memory bloat and context lifecycle exhaustion over large data sets.
            using var scope = _scopeFactory.CreateScope();
            var values = scope.ServiceProvider.GetRequiredService<ICustomFieldValueRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<ICustomFieldsUnitOfWork>();

            var batch = await values
                .AsQueryableIgnoreFilters()
                .Where(v =>
                    dateDefinitionIds.Contains(v.CustomFieldId)
                    && v.ValueDate != null
                    && v.ValueDateOnly == null
                    && !failedIds.Contains(v.Id)
                )
                .OrderBy(v => v.Id)
                .Take(BatchSize)
                .ToListAsync(ct);

            if (batch.Count == 0)
            {
                break;
            }

            foreach (var row in batch)
            {
                // ValueDate is preserved for backward compatibility -- only ValueDateOnly is populated.
                row.ValueDateOnly = DateOnly.FromDateTime(row.ValueDate!.Value);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
                // Only counted as moved AFTER a successful flush of the
                // whole batch -- never per-row, never optimistically before
                // the save, same convention this module's other one-shot
                // commands use.
                moved += batch.Count;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Date-value move batch of {Count} CustomFieldValue rows failed to persist -- recording every row in the batch as failed",
                    batch.Count
                );
                // Every row in the failed batch is recorded (not just the
                // one whose iteration triggered the flush) -- same
                // batch-level failure granularity this module's other
                // one-shot commands already use. Also excluded from every
                // later query THIS run so the loop makes forward progress
                // instead of re-selecting the same failing rows forever.
                foreach (var row in batch)
                {
                    failures.Add(
                        new DateValueMoveFailureDetail(
                            row.Id,
                            row.TenantId,
                            ex.GetBaseException().Message
                        )
                    );
                    failedIds.Add(row.Id);
                }
            }
        }

        return (moved, failures);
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
        var moved = 0;
        var failures = new List<DateValueMoveFailureDetail>();

        if (dateVersionIds.Count == 0)
        {
            return (moved, failures);
        }

        var failedIds = new HashSet<Guid>();

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            using var scope = _scopeFactory.CreateScope();
            var values = scope.ServiceProvider.GetRequiredService<IEntityFieldValueRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<ICustomFieldsUnitOfWork>();

            var batch = await values
                .AsQueryableIgnoreFilters()
                .Where(v =>
                    dateVersionIds.Contains(v.FieldVersionId)
                    && v.ValueDate != null
                    && v.ValueDateOnly == null
                    && !failedIds.Contains(v.Id)
                )
                .OrderBy(v => v.Id)
                .Take(BatchSize)
                .ToListAsync(ct);

            if (batch.Count == 0)
            {
                break;
            }

            foreach (var row in batch)
            {
                row.ValueDateOnly = DateOnly.FromDateTime(row.ValueDate!.Value);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
                moved += batch.Count;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Date-value move batch of {Count} EntityFieldValue rows failed to persist -- recording every row in the batch as failed",
                    batch.Count
                );
                foreach (var row in batch)
                {
                    failures.Add(
                        new DateValueMoveFailureDetail(
                            row.Id,
                            row.TenantId,
                            ex.GetBaseException().Message
                        )
                    );
                    failedIds.Add(row.Id);
                }
            }
        }

        return (moved, failures);
    }
}
