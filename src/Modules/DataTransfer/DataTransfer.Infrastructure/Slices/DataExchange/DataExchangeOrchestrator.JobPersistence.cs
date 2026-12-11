using Core.Infrastructure.Outbox;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Cancellation polling, optimistic-concurrency job ledger mutations, and pending outbox cleanup
/// for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    private async Task<bool> IsCancellationRequestedAsync(
        Guid jobId,
        CancellationToken runCt,
        CancellationToken hostCt
    )
    {
        if (runCt.IsCancellationRequested || hostCt.IsCancellationRequested)
            return true;

        using (BeginDataExchangeScope("DataExchangeOrchestrator.IsCancellationRequested"))
        {
            var status = await _db
                .Jobs.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(j => !j.IsDeleted && j.Id == jobId)
                .Select(j => j.Status)
                .FirstOrDefaultAsync(hostCt);

            return status == DataTransferJobStatus.Cancelled;
        }
    }

    private Task<bool> TrySaveChunkProgressAsync(
        DataTransferJob job,
        int totalRowsObserved,
        int processedRows,
        int committedRows,
        int createdRows,
        int updatedRows,
        int rejectedRows,
        CancellationToken ct
    ) =>
        TrySaveJobMutationAsync(
            job,
            j =>
            {
                j.ProcessedRows = processedRows;
                j.CommittedRows = committedRows;
                j.CreatedRows = createdRows;
                j.UpdatedRows = updatedRows;
                j.RejectedRows = rejectedRows;
                j.ModifiedAt = DateTime.UtcNow;
            },
            applyOnConcurrentCancel: j =>
            {
                j.TotalRows = Math.Max(j.TotalRows, totalRowsObserved);
                j.ProcessedRows = processedRows;
                j.CommittedRows = committedRows;
                j.CreatedRows = createdRows;
                j.UpdatedRows = updatedRows;
                j.RejectedRows = rejectedRows;
                j.ModifiedAt = DateTime.UtcNow;
                j.CompletedAtUtc ??= DateTime.UtcNow;
                j.ErrorSummary =
                    $"Job cancelled by user after {processedRows} processed row(s) ({committedRows} committed, {createdRows} created, {updatedRows} updated).";
            },
            ct,
            expectedPreMutationStatus: DataTransferJobStatus.Running
        );

    private async Task<bool> TrySaveJobMutationAsync(
        DataTransferJob job,
        Action<DataTransferJob> applyMutation,
        Action<DataTransferJob>? applyOnConcurrentCancel,
        CancellationToken ct,
        DataTransferJobStatus? expectedPreMutationStatus = null,
        Func<DataTransferJob, bool>? verifyReloadedState = null
    )
    {
        if (expectedPreMutationStatus.HasValue && job.Status != expectedPreMutationStatus.Value)
            return false;
        if (verifyReloadedState is not null && !verifyReloadedState(job))
            return false;

        applyMutation(job);
        job.RowVersion = Guid.NewGuid().ToByteArray();

        using (BeginDataExchangeScope("DataExchangeOrchestrator.SaveJobMutation"))
        {
            try
            {
                await _db.SaveChangesAsync(ct);
                return true;
            }
            catch (DbUpdateConcurrencyException)
            {
                DetachPendingOutboxMessages();
                job.ClearDomainEvents();
                await _db.Entry(job).ReloadAsync(CancellationToken.None);

                if (job.Status == DataTransferJobStatus.Cancelled)
                {
                    if (applyOnConcurrentCancel is not null)
                    {
                        applyOnConcurrentCancel(job);
                        job.CompletedAtUtc ??= DateTime.UtcNow;
                        job.RowVersion = Guid.NewGuid().ToByteArray();
                        try
                        {
                            await _db.SaveChangesAsync(CancellationToken.None);
                        }
                        catch (DbUpdateConcurrencyException)
                        {
                            DetachPendingOutboxMessages();
                            job.ClearDomainEvents();
                            await _db.Entry(job).ReloadAsync(CancellationToken.None);
                        }
                    }
                    else if (job.CompletedAtUtc is null)
                    {
                        job.CompletedAtUtc = DateTime.UtcNow;
                        job.RowVersion = Guid.NewGuid().ToByteArray();
                        try
                        {
                            await _db.SaveChangesAsync(CancellationToken.None);
                        }
                        catch (DbUpdateConcurrencyException)
                        {
                            DetachPendingOutboxMessages();
                            job.ClearDomainEvents();
                            await _db.Entry(job).ReloadAsync(CancellationToken.None);
                        }
                    }

                    return false;
                }

                // Never overwrite another worker's claim or terminal transition on reload.
                if (
                    expectedPreMutationStatus.HasValue
                    && job.Status != expectedPreMutationStatus.Value
                )
                    return false;
                if (verifyReloadedState is not null && !verifyReloadedState(job))
                    return false;

                applyMutation(job);
                job.RowVersion = Guid.NewGuid().ToByteArray();
                try
                {
                    await _db.SaveChangesAsync(ct);
                    return true;
                }
                catch (DbUpdateConcurrencyException)
                {
                    DetachPendingOutboxMessages();
                    job.ClearDomainEvents();
                    await _db.Entry(job).ReloadAsync(CancellationToken.None);
                    return false;
                }
            }
        }
    }

    private void DetachPendingOutboxMessages()
    {
        foreach (
            var entry in _db
                .ChangeTracker.Entries<OutboxMessage>()
                .Where(e => e.State == EntityState.Added)
                .ToList()
        )
        {
            entry.State = EntityState.Detached;
        }

        foreach (
            var entry in _db
                .ChangeTracker.Entries<ExternalLegacyKeyMap>()
                .Where(e => e.State == EntityState.Added)
                .ToList()
        )
        {
            entry.State = EntityState.Detached;
        }
    }

    private async Task SaveCancelledJobSafeAsync(
        DataTransferJob job,
        string defaultSummary,
        CancellationToken ct
    ) =>
        await TrySaveJobMutationAsync(
            job,
            j =>
            {
                j.Status = DataTransferJobStatus.Cancelled;
                j.CompletedAtUtc ??= DateTime.UtcNow;
                j.ErrorSummary ??= defaultSummary;
            },
            applyOnConcurrentCancel: j =>
            {
                j.CompletedAtUtc ??= DateTime.UtcNow;
                j.ErrorSummary ??= defaultSummary;
            },
            ct
        );

    private async Task SaveFailedJobSafeAsync(
        DataTransferJob job,
        string errorSummary,
        CancellationToken ct
    ) =>
        await TrySaveJobMutationAsync(
            job,
            j =>
            {
                j.Status = DataTransferJobStatus.Failed;
                j.ErrorSummary = errorSummary;
                j.CompletedAtUtc = DateTime.UtcNow;
            },
            applyOnConcurrentCancel: j =>
            {
                j.CompletedAtUtc ??= DateTime.UtcNow;
            },
            ct
        );
}
