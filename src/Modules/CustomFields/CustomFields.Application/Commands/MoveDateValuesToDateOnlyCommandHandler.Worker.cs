using CustomFields.Application.Abstractions;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Commands;

public sealed partial class MoveDateValuesToDateOnlyCommandHandler
{
    private async Task<(int Moved, List<DateValueMoveFailureDetail> Failures)> MoveCustomFieldValueRowsAsync(
        HashSet<Guid> dateDefinitionIds, CancellationToken ct)
    {
        var moved = 0;
        var failures = new List<DateValueMoveFailureDetail>();

        if (dateDefinitionIds.Count == 0)
        {
            return (moved, failures);
        }

        // Scoped to THIS table's pass only -- see this class's own doc
        // comment (TERMINATION / RE-RUNNABILITY) for why this must be
        // excluded-from-requery rather than retried.
        var failedIds = new HashSet<Guid>();

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            // Fresh DI scope per BATCH, for BOTH the read and the write --
            // see this class's own doc comment (PAGING) for why the read
            // side must be paged here unlike this module's other one-shot
            // commands, and why a single shared context across the whole
            // run is unsafe.
            using var scope = _scopeFactory.CreateScope();
            var values = scope.ServiceProvider.GetRequiredService<ICustomFieldValueRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<ICustomFieldsUnitOfWork>();

            var batch = await values.AsQueryableIgnoreFilters()
                .Where(v => dateDefinitionIds.Contains(v.CustomFieldId)
                    && v.ValueDate != null
                    && v.ValueDateOnly == null
                    && !failedIds.Contains(v.Id))
                .OrderBy(v => v.Id)
                .Take(BatchSize)
                .ToListAsync(ct);

            if (batch.Count == 0)
            {
                break;
            }

            foreach (var row in batch)
            {
                // ValueDate residue is left exactly as it is (R6: "do not
                // clear it") -- only ValueDateOnly is set here.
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
                    batch.Count);
                // Every row in the failed batch is recorded (not just the
                // one whose iteration triggered the flush) -- same
                // batch-level failure granularity this module's other
                // one-shot commands already use. Also excluded from every
                // later query THIS run so the loop makes forward progress
                // instead of re-selecting the same failing rows forever.
                foreach (var row in batch)
                {
                    failures.Add(new DateValueMoveFailureDetail(row.Id, row.TenantId, ex.GetBaseException().Message));
                    failedIds.Add(row.Id);
                }
            }
        }

        return (moved, failures);
    }

    private async Task<(int Moved, List<DateValueMoveFailureDetail> Failures)> MoveEntityFieldValueRowsAsync(
        HashSet<Guid> dateVersionIds, CancellationToken ct)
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

            var batch = await values.AsQueryableIgnoreFilters()
                .Where(v => dateVersionIds.Contains(v.FieldVersionId)
                    && v.ValueDate != null
                    && v.ValueDateOnly == null
                    && !failedIds.Contains(v.Id))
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
                    batch.Count);
                foreach (var row in batch)
                {
                    failures.Add(new DateValueMoveFailureDetail(row.Id, row.TenantId, ex.GetBaseException().Message));
                    failedIds.Add(row.Id);
                }
            }
        }

        return (moved, failures);
    }
}
