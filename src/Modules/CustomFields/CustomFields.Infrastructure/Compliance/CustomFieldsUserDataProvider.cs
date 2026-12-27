using Core.Application.Abstractions.Compliance;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.Compliance;

/// <summary>
/// Exports the custom-field values held about a data subject, for DSR access requests — finding F-5.
///
/// WHY THIS DID NOT EXIST, AND WHAT ITS ABSENCE MEANT
/// -------------------------------------------------
/// Only Identity and Compliance registered an <see cref="IUserDataProvider"/>. <c>DsrExecutionJob</c>
/// fans out over the registered providers, so a data-subject access request returned <b>nothing</b>
/// from custom fields — and the corresponding
/// <see cref="CustomFieldsUserDataAnonymizer">erasure path</see> left every value row intact while
/// the DSR machinery reported success.
///
/// A custom field holds whatever a tenant chooses to put in it. This module ships a
/// <c>LongText</c> type and a <c>Sensitivity</c> classification precisely because tenants store
/// free-text notes, and the extensible entity types include people. So the omission was not
/// theoretical.
///
/// COVERAGE IS DECLARED, NOT IMPLIED — READ THIS BEFORE TRUSTING THE OUTPUT
/// -----------------------------------------------------------------------
/// A DSR subject is an Identity <c>User</c> or <c>CustomerAccount</c> id (see <see cref="SubjectType"/>).
/// Custom-field values are keyed by <c>OwnerEntityId</c>, which is the id of whatever entity the
/// field is attached to. Those two coincide for the entity types that ARE the subject —
/// <c>identity.customer-account</c> and <c>identity.user</c> are both registered extensible types — and they do
/// NOT coincide for person-like entities owned by other modules (<c>contact.person</c>, <c>staff</c>),
/// whose owner id is that module's own primary key.
///
/// Resolving "which contact person is this Identity user?" needs a cross-module identity-resolution
/// contract that <b>does not exist in this product</b>. It is the same gap prerequisite P-1 names.
/// This provider therefore exports what it can prove is the subject's, and states its scope in the
/// payload rather than letting an incomplete answer look complete. An export that silently omits
/// data is the failure mode this whole finding is about; annotating the scope is the honest
/// alternative until P-1 lands.
/// </summary>
public sealed class CustomFieldsUserDataProvider(
    CustomFieldsDbContext context,
    ILogger<CustomFieldsUserDataProvider> logger
) : IUserDataProvider
{
    public string ModuleName => "CustomFields";

    /// <summary>
    /// Stated in the export itself. A data subject and an auditor both need to know which records
    /// were searched — and a scope note in the response is the only place either of them will see it.
    /// </summary>
    private const string CoverageNote =
        "Includes custom-field values attached directly to this account. Values attached to related "
        + "records owned by other modules (for example a person or staff record) are exported by "
        + "those modules and are not resolvable from here.";

    public async Task<UserDataExportSection> ExportUserDataAsync(
        Guid subjectId,
        SubjectType subjectType,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var data = new Dictionary<string, object?>
        {
            // First key, deliberately: whoever reads this payload should meet the scope before the
            // values, not after.
            ["coverage"] = CoverageNote,
        };

        // IgnoreQueryFilters: a DSR is executed by a background job with no ambient tenant context,
        // so we explicitly enforce the DSR's verified TenantId boundary when tenant-scoped.
        var values = await context
            .EntityFieldValues.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(v =>
                v.OwnerEntityId == subjectId
                && !v.IsDeleted
                && (!tenantId.HasValue || v.TenantId == tenantId.Value)
            )
            .Select(v => new
            {
                v.EntityTypeKey,
                v.FieldDefinitionId,
                v.ValueText,
                v.ValueLongText,
                v.ValueNumber,
                v.ValueBoolean,
                v.ValueDate,
                v.ValueDateOnly,
                v.ValueTimeZoneId,
                v.ValueCurrencyCode,
                v.CreatedAt,
                v.ModifiedAt,
            })
            .ToListAsync(ct);

        // The legacy table, still dual-written. Exported separately rather than merged.
        var legacyValues = await context
            .CustomFieldValues.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(v =>
                v.OwnerEntityId == subjectId
                && !v.IsDeleted
                && (!tenantId.HasValue || v.TenantId == tenantId.Value)
            )
            .Select(v => new
            {
                v.EntityTypeKey,
                v.CustomFieldId,
                v.ValueText,
                v.ValueNumber,
                v.ValueBoolean,
                v.ValueDate,
                v.CreatedAt,
                v.ModifiedAt,
            })
            .ToListAsync(ct);

        // Field LABELS, resolved within the tenant/global definition boundary so the export is readable.
        var definitionIds = values
            .Select(v => v.FieldDefinitionId)
            .Concat(legacyValues.Select(v => v.CustomFieldId))
            .Distinct()
            .ToList();

        var labels =
            definitionIds.Count == 0
                ? []
                : await context
                    .CustomFields.AsNoTracking()
                    .IgnoreQueryFilters()
                    .Where(f =>
                        definitionIds.Contains(f.Id)
                        && (
                            !tenantId.HasValue || f.TenantId == tenantId.Value || f.TenantId == null
                        )
                    )
                    .Select(f => new
                    {
                        f.Id,
                        f.Key,
                        f.LabelEn,
                        f.LabelAr,
                    })
                    .ToListAsync(ct);

        data["values"] = values;
        data["legacyValues"] = legacyValues;
        data["fieldLabels"] = labels;

        logger.LogInformation(
            "[CustomFields] Exported {Count} custom-field values ({Legacy} legacy) for subject {SubjectId} ({SubjectType})",
            values.Count,
            legacyValues.Count,
            subjectId,
            subjectType
        );

        return new UserDataExportSection(ModuleName, data);
    }
}
