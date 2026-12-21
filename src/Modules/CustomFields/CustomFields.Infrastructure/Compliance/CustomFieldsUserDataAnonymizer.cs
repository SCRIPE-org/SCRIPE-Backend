using Core.Application.Abstractions.Compliance;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.Compliance;

/// <summary>
/// Erases the custom-field values held about a data subject — finding F-5.
///
/// See <see cref="CustomFieldsUserDataProvider"/> for why this module had no DSR participation at
/// all, and for the coverage limit that applies identically here: a subject id matches an
/// <c>OwnerEntityId</c> only for entity types that ARE the subject (<c>identity.customer-account</c>,
/// <c>identity.admin</c>). Values on person-like records owned by other modules are not resolvable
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
        try
        {
            // Child option rows first. EntityFieldValueOption FKs to EntityFieldValue, and the
            // configured delete behaviour is not a cascade on every provider -- deleting the parent
            // first would either fail or orphan the children depending on provider.
            var ownedValueIds = await context
                .EntityFieldValues.AsNoTracking()
                .IgnoreQueryFilters()
                .Where(v =>
                    v.OwnerEntityId == subjectId
                    && (!tenantId.HasValue || v.TenantId == tenantId.Value)
                )
                .Select(v => v.Id)
                .ToListAsync(ct);

            var optionsDeleted =
                ownedValueIds.Count == 0
                    ? 0
                    : await context
                        .EntityFieldValueOptions.IgnoreQueryFilters()
                        .Where(o => ownedValueIds.Contains(o.EntityFieldValueId))
                        .ExecuteDeleteAsync(ct);

            var valuesDeleted = await context
                .EntityFieldValues.IgnoreQueryFilters()
                .Where(v =>
                    v.OwnerEntityId == subjectId
                    && (!tenantId.HasValue || v.TenantId == tenantId.Value)
                )
                .ExecuteDeleteAsync(ct);

            // The legacy table is still dual-written, so a subject's data can live in
            // either or both. Erasing one and not the other leaves the data recoverable.
            var legacyDeleted = await context
                .CustomFieldValues.IgnoreQueryFilters()
                .Where(v =>
                    v.OwnerEntityId == subjectId
                    && (!tenantId.HasValue || v.TenantId == tenantId.Value)
                )
                .ExecuteDeleteAsync(ct);

            var total = optionsDeleted + valuesDeleted + legacyDeleted;

            logger.LogInformation(
                "[CustomFields] Erased {Total} custom-field rows for subject {SubjectId} ({SubjectType}): "
                    + "{Values} values, {Options} option selections, {Legacy} legacy values",
                total,
                subjectId,
                subjectType,
                valuesDeleted,
                optionsDeleted,
                legacyDeleted
            );

            return new AnonymizationResult(ModuleName, total, Success: true);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[CustomFields] Erasure failed for subject {SubjectId}", subjectId);
            return new AnonymizationResult(ModuleName, 0, Success: false, Error: ex.Message);
        }
    }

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
