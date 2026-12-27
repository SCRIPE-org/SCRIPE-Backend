using Core.Application.Abstractions.Compliance;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.Compliance;

/// <summary>
/// Erases the custom-field values held about a data subject — finding F-5.
///
/// See <see cref="CustomFieldsUserDataProvider"/> for why this module had no DSR participation at
/// all, and for the coverage limit that applies identically here: a subject id matches an
/// <c>OwnerEntityId</c> only for entity types that ARE the subject (<c>identity.customer-account</c>,
/// <c>identity.user</c>). Values on person-like records owned by other modules are not resolvable
/// from here, and closing that needs prerequisite P-1's cross-module contract.
///
/// DELETED, NOT TOKEN-REPLACED, AND THAT IS DELIBERATE
/// ---------------------------------------------------
/// Every other anonymizer in the product overwrites known PII columns with a stable token, which
/// works because it knows what each column means — an email stays shaped like an email. A custom
/// field has no such contract: the same row could hold a shirt size or a medical note, and eight
/// typed value columns include <c>decimal</c>, <c>bool</c> and <c>DateOnly</c>, none of which can
/// carry an "ANONYMIZED-…" token at all. Writing a token into the text column and leaving the
/// numeric ones untouched would be erasure in name only.
///
/// So the rows are removed. Custom-field values carry no analytical meaning once detached from their
/// subject, so there is nothing to preserve by keeping a hollowed-out row.
///
/// A HARD DELETE, BECAUSE A SOFT DELETE IS NOT ERASURE
/// ---------------------------------------------------
/// <c>ExecuteDeleteAsync</c>, not the repository's <c>Delete</c>. A soft delete leaves the values in
/// the table with <c>IsDeleted = true</c> — still readable by anything using
/// <c>IgnoreQueryFilters</c>, including the export path above and the retention sweep. Reporting a
/// completed erasure while the data is still stored is precisely the class of untruth this batch of
/// findings is about.
///
/// Idempotent, as the contract requires: a second run matches no rows and reports zero.
/// </summary>
public sealed class CustomFieldsUserDataAnonymizer(
    CustomFieldsDbContext context,
    ILogger<CustomFieldsUserDataAnonymizer> logger
) : IUserDataAnonymizer
{
    public string ModuleName => "CustomFields";

    public async Task<AnonymizationResult> AnonymizeUserDataAsync(
        Guid subjectId,
        SubjectType subjectType,
        string anonymizedToken,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            var owner = new DsrFieldOwner(context, subjectId, subjectType, tenantId);
            if (context.Database.CurrentTransaction is { } currentTransaction)
                return await EraseWithSavepointAsync(owner, currentTransaction, ct);

            var strategy = context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(
                async token =>
                {
                    await using var transaction = await context.Database.BeginTransactionAsync(
                        token
                    );
                    var result = await EraseAsync(owner, token);
                    if (result.Success)
                        await transaction.CommitAsync(token);
                    return result;
                },
                ct
            );
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[CustomFields] Erasure failed for subject {SubjectId}", subjectId);
            return new AnonymizationResult(ModuleName, 0, Success: false, Error: ex.Message);
        }
    }

    private async Task<AnonymizationResult> EraseWithSavepointAsync(
        DsrFieldOwner owner,
        IDbContextTransaction transaction,
        CancellationToken ct
    )
    {
        // A caller may continue its transaction after erasure fails. Never leave it with
        // only the option rows removed, even when the request token has been cancelled.
        if (!transaction.SupportsSavepoints)
            return new AnonymizationResult(
                ModuleName,
                0,
                Success: false,
                Error: "Custom-field erasure requires a savepoint in the current transaction."
            );

        var savepoint = "cf_" + Guid.NewGuid().ToString("N")[..24];
        await transaction.CreateSavepointAsync(savepoint, ct);
        var completed = false;
        try
        {
            var result = await EraseAsync(owner, ct);
            ct.ThrowIfCancellationRequested();
            completed = result.Success;
            return result;
        }
        finally
        {
            if (!completed)
                await transaction.RollbackToSavepointAsync(savepoint, CancellationToken.None);
            await transaction.ReleaseSavepointAsync(savepoint, CancellationToken.None);
        }
    }

    private async Task<AnonymizationResult> EraseAsync(DsrFieldOwner owner, CancellationToken ct)
    {
        // The FK cascades. A child whose tenant disagrees with its parent must stop erasure
        // before deleting that parent. Keep ownership checks in SQL at mutation time.
        var options = context.EntityFieldValueOptions.IgnoreQueryFilters();
        if (
            await options.AnyAsync(
                o =>
                    owner.Values.Any(v => v.Id == o.EntityFieldValueId && v.TenantId != o.TenantId),
                ct
            )
        )
            return InconsistentOwner();

        var optionsDeleted = await options
            .Where(o =>
                owner.Values.Any(v => v.Id == o.EntityFieldValueId && v.TenantId == o.TenantId)
            )
            .ExecuteDeleteAsync(ct);
        var valuesDeleted = await owner
            .Values.Where(v => !options.Any(o => o.EntityFieldValueId == v.Id))
            .ExecuteDeleteAsync(ct);
        if (await owner.Values.AnyAsync(ct))
            return InconsistentOwner();

        var legacyDeleted = await owner.LegacyValues.ExecuteDeleteAsync(ct);
        var total = optionsDeleted + valuesDeleted + legacyDeleted;
        logger.LogInformation(
            "[CustomFields] Erased {Total} custom-field rows for {EntityType}: "
                + "{Values} values, {Options} option selections, {Legacy} legacy values",
            total,
            owner.EntityTypeKey,
            valuesDeleted,
            optionsDeleted,
            legacyDeleted
        );

        return new AnonymizationResult(ModuleName, total, Success: true);
    }

    private AnonymizationResult InconsistentOwner() =>
        new(
            ModuleName,
            0,
            Success: false,
            Error: "Custom-field ownership changed or is inconsistent."
        );

    /// <summary>
    /// CustomFields enforces no retention category of its own.
    ///
    /// <para>
    /// Declined explicitly rather than answered with a zero — that ambiguity is exactly what let two
    /// dead branches and one fabricated count survive elsewhere in this subsystem (findings F-1 and
    /// F-2). A custom-field value's lifetime belongs to the record it hangs off, so it is erased when
    /// that record's owner is erased, not on an independent schedule.
    /// </para>
    /// </summary>
    public Task<RetentionEnforcementOutcome> EnforceRetentionPolicyAsync(
        Guid tenantId,
        string category,
        int retentionDays,
        string expiryAction,
        CancellationToken ct = default
    ) =>
        Task.FromResult(
            RetentionEnforcementOutcome.NotApplicable(
                $"CustomFields enforces no retention category of its own (asked for '{category}'). "
                    + "Custom-field values are erased with the record they belong to."
            )
        );
}
