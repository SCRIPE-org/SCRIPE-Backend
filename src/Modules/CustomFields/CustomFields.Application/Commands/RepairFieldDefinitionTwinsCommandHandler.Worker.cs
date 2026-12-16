using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Commands;

/// <summary>
/// Batch flush worker for <see cref="RepairFieldDefinitionTwinsCommandHandler"/>.
/// </summary>
public sealed partial class RepairFieldDefinitionTwinsCommandHandler
{
    private async Task<int> FlushRepairBatchAsync(
        List<(CustomField Source, FieldDefinition Twin)> pending,
        IReadOnlyDictionary<Guid, FieldVersion> versionsByDefinitionId,
        IReadOnlyDictionary<Guid, IReadOnlyList<FieldOption>> optionsByVersionId,
        List<RepairFailureDetail> failures,
        CancellationToken ct
    )
    {
        if (pending.Count == 0)
        {
            return 0;
        }

        using var scope = _scopeFactory.CreateScope();
        var definitions = scope.ServiceProvider.GetRequiredService<IFieldDefinitionRepository>();
        var versions = scope.ServiceProvider.GetRequiredService<IFieldVersionRepository>();
        var options = scope.ServiceProvider.GetRequiredService<IFieldOptionRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<ICustomFieldsUnitOfWork>();

        foreach (var (source, twin) in pending)
        {
            twin.LabelEn = source.LabelEn;
            twin.LabelAr = source.LabelAr;
            twin.IsRequired = source.IsRequired;
            twin.SortOrder = source.SortOrder;
            twin.IsActive = source.IsActive; // D27: own column, never mapped onto Status
            definitions.UpdateMirroredFields(twin);

            if (!versionsByDefinitionId.TryGetValue(twin.Id, out var version))
            {
                // No Published version on an already-existing twin --
                // same defensive skip UpdateCustomFieldCommandHandler
                // uses: mirror only the definition-level fields above and
                // move on rather than fail the whole row.
                continue;
            }

            version.PlaceholderEn = source.PlaceholderEn;
            version.PlaceholderAr = source.PlaceholderAr;
            versions.Update(version);

            // Versions bound to a shared OptionSetVersion derive their FieldOption rows from that
            // option set (carrying OptionSetItemId links). Running legacy inline BuildOptions here
            // would deactivate option-set-owned choices and insert unlinked positional opt-N rows.
            if (version.OptionSetVersionId.HasValue)
            {
                continue;
            }

            var existingOptions = optionsByVersionId.TryGetValue(version.Id, out var existing)
                ? existing
                : (IReadOnlyList<FieldOption>)Array.Empty<FieldOption>();
            // Wave 2 Step 2.1 Task 10 (D34, carried forward from Task 9's review): this
            // was the 3rd hardcoded `== CustomFieldValueType.Select` BuildOptions gate
            // Task 9's pre-plan analysis flagged (FieldDefinitionBundleBuilder.Build and
            // UpdateCustomFieldCommandHandler's own twin-reconcile gate were converted by
            // Task 9; this one was left out-of-scope for that task's file list). Now
            // shares the same registry-driven SelectOptionsOwnership.OwnsOptions check.
            var desiredOptions = _registry.OwnsOptions(source.ValueType)
                ? FieldDefinitionBundleBuilder.BuildOptions(
                    source.Options,
                    version.Id,
                    source.TenantId,
                    source.OptionsAr
                )
                : (IReadOnlyList<FieldOption>)Array.Empty<FieldOption>();

            var liveByKey = existingOptions.ToDictionary(o => o.Key, StringComparer.Ordinal);
            var toAdd = new List<FieldOption>();
            foreach (var desired in desiredOptions)
            {
                if (liveByKey.TryGetValue(desired.Key, out var live))
                {
                    live.LabelEn = desired.LabelEn;
                    live.LabelAr = desired.LabelAr;
                    live.SortOrder = desired.SortOrder;
                    live.Status = FieldOptionStatus.Active;
                    options.Update(live);
                }
                else
                {
                    toAdd.Add(desired);
                }
            }

            // Surplus rows are marked Deactivated, NEVER soft-deleted via
            // DeleteRange -- FieldOption's (FieldVersionId, Key) unique
            // index has no HasFilter on any provider, so a soft-deleted
            // row would still occupy its key and the next repair-sync run
            // reintroducing that same key would throw a
            // DbUpdateException. See this command's own doc comment.
            var desiredKeys = desiredOptions.Select(o => o.Key).ToHashSet(StringComparer.Ordinal);
            var surplus = existingOptions.Where(o => !desiredKeys.Contains(o.Key)).ToList();
            foreach (var deactivated in surplus)
            {
                deactivated.Status = FieldOptionStatus.Deactivated;
                options.Update(deactivated);
            }

            if (toAdd.Count > 0)
            {
                await options.AddRangeAsync(toAdd, ct);
            }
        }

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            // Only counted as repaired AFTER a successful flush of the
            // whole batch -- never per-row, never optimistically before
            // the save, same convention BackfillEntityFieldValuesCommandHandler
            // uses for ValuesCreated.
            return pending.Count;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Twin repair-sync batch of {Count} rows failed to persist -- recording every row in the batch as failed",
                pending.Count
            );
            // Every row in the failed batch is recorded as a failure, not
            // just the one whose iteration happened to trigger the flush
            // -- same batch-level failure granularity
            // BackfillEntityFieldValuesCommandHandler's own doc comment
            // discloses as the trade for not doing per-row isolation at
            // this volume.
            foreach (var (source, _) in pending)
            {
                failures.Add(new RepairFailureDetail(source.Id, ex.GetBaseException().Message));
            }
            return 0;
        }
        finally
        {
            // The scope (and its DbContext/change tracker) is disposed
            // when this method returns regardless of outcome -- a failed
            // batch's Modified-state entities die with it instead of
            // poisoning the next batch's flush.
            pending.Clear();
        }
    }
}
