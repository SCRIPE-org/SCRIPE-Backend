using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// Shared conditional batch executor for migrating <c>ValueDate</c> to <c>ValueDateOnly</c>
/// across <see cref="CustomFieldValueRepository"/> and <see cref="EntityFieldValueRepository"/>
/// without duplicating grouping, transaction, or stale-row detection logic.
/// </summary>
internal static class DateValueMigrationHelper
{
    internal static DateTime EnsureUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    internal static async Task<DateValueStampBatchResult> StampRelationalAsync(
        DbContext context,
        IReadOnlyList<DateValueStampCandidate> candidates,
        Func<
            IReadOnlyList<Guid>,
            DateTime,
            DateOnly,
            CancellationToken,
            Task<int>
        > executeGroupUpdateAsync,
        Func<
            IReadOnlyList<Guid>,
            CancellationToken,
            Task<IReadOnlyList<Guid>>
        > findRemainingNullDateOnlyAsync,
        CancellationToken ct
    )
    {
        if (candidates.Count == 0)
        {
            return new DateValueStampBatchResult(0, Array.Empty<Guid>());
        }

        async Task<DateValueStampBatchResult> ExecuteBatchesAsync(CancellationToken token)
        {
            var moved = 0;
            var skipped = new List<Guid>();

            foreach (
                var group in candidates.GroupBy(c =>
                    (EnsureUtc(c.ExpectedValueDateUtc), c.NewValueDateOnly)
                )
            )
            {
                var ids = group.Select(g => g.RowId).Distinct().ToArray();
                var (expectedUtc, newDateOnly) = group.Key;
                var affected = await executeGroupUpdateAsync(ids, expectedUtc, newDateOnly, token);
                moved += affected;

                if (affected >= ids.Length)
                {
                    continue;
                }

                // Rows still carrying !IsDeleted && ValueDateOnly == null had their ValueDate
                // edited concurrently between batch read and this conditional update. Exclude
                // them for the remainder of the current run so the paged loop terminates.
                var stillNullIds = await findRemainingNullDateOnlyAsync(ids, token);
                foreach (var stillNullId in stillNullIds)
                {
                    skipped.Add(stillNullId);
                }
            }

            return new DateValueStampBatchResult(moved, skipped);
        }

        if (context.Database.CurrentTransaction is not null)
        {
            return await ExecuteBatchesAsync(ct);
        }

        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(
            async token =>
            {
                await using var tx = await context.Database.BeginTransactionAsync(token);
                var result = await ExecuteBatchesAsync(token);
                await tx.CommitAsync(token);
                return result;
            },
            ct
        );
    }
}
