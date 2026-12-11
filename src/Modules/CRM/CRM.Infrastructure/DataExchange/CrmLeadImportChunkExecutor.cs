using Core.Application.Abstractions;
using Core.Application.DataExchange;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Chunk import executor for <see cref="CrmLeadDataExchangeProvider"/>.
/// </summary>
internal static partial class CrmLeadImportChunkExecutor
{
    public static async ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
        CRMDbContext db,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context,
        ICurrentUser? currentUser = null,
        ICrmRecordVisibilityPolicy? visibilityPolicy = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null,
        IIdEncryptionService? idEncryption = null
    )
    {
        if (
            !CrmDataExchangeSecurityHelper.TryValidateImportContext(
                context,
                currentUser,
                visibilityPolicy,
                restrictedFieldsResolver,
                out var enforceVisibility,
                out var callerUserId
            )
        )
        {
            return CrmDataExchangeSecurityHelper.CreateChunkForbiddenResult(rows);
        }

        var expandedRestricted =
            await CrmDataExchangeSecurityHelper.ResolveExpandedRestrictedFieldsAsync(
                restrictedFieldsResolver,
                currentUser,
                "crm.leads",
                CrmDataExchangeSecurityHelper.LeadAliases,
                context.CancellationToken
            );
        var grantCache = new Dictionary<CrmGrantEntityType, CrmActiveGrants>();

        var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
        var createdCount = 0;
        var utcNow = DateTime.UtcNow;

        var existingById = await LoadExistingByIdsAsync(db, rows, context, idEncryption);
        var existingByEmail = await LoadExistingByEmailAsync(db, rows, context);
        var leadPipeline = await db
            .Pipelines.AsNoTracking()
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .AsSplitQuery()
            .Where(p => p.TenantId == context.TenantId && !p.IsDeleted && p.EntityType == "lead")
            .OrderByDescending(p => p.IsDefault)
            .FirstOrDefaultAsync(context.CancellationToken);

        foreach (var row in rows)
        {
            if (
                !TryValidateAndResolveRow(
                    row,
                    context,
                    existingById,
                    existingByEmail,
                    idEncryption,
                    out var earlyError,
                    out var title,
                    out var email,
                    out var phone,
                    out var currency,
                    out var existing,
                    out var parsedEstimatedValue,
                    out var parsedStatus,
                    out var parsedDecision
                )
            )
            {
                outcomes.Add(earlyError!);
                continue;
            }

            if (
                existing is not null
                && enforceVisibility
                && !await CrmDataExchangeSecurityHelper.IsRecordVisibleAsync(
                    existing,
                    context.TenantId,
                    callerUserId,
                    visibilityPolicy!,
                    CrmGrantEntityType.Lead,
                    grantCache,
                    context.CancellationToken
                )
            )
            {
                outcomes.Add(
                    CrmDataExchangeSecurityHelper.CreateVisibilityDeniedOutcome(
                        row,
                        "Email",
                        "Target lead is outside caller visibility scope."
                    )
                );
                continue;
            }

            if (
                CrmDataExchangeSecurityHelper.FindRestrictedWriteColumn(
                    row,
                    context,
                    existing is not null,
                    expandedRestricted,
                    CrmDataExchangeSecurityHelper.LeadWriteFieldRules
                ) is
                { } restrictedCol
            )
            {
                outcomes.Add(
                    CrmDataExchangeSecurityHelper.CreateFieldRestrictedOutcome(
                        row,
                        restrictedCol,
                        "crm.leads"
                    )
                );
                continue;
            }

            if (existing is null)
            {
                var lead = CreateLeadFromRow(
                    row,
                    context,
                    title,
                    email,
                    phone,
                    currency,
                    parsedEstimatedValue,
                    parsedStatus,
                    parsedDecision,
                    utcNow
                );
                await db.Leads.AddAsync(lead, context.CancellationToken);
                if (email is not null)
                    existingByEmail[email] = lead;

                createdCount++;
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        true,
                        lead.Id,
                        true,
                        row.ExternalKey,
                        null,
                        null,
                        null
                    )
                );
            }
            else
            {
                if (existing.Status is LeadStatus.Converted or LeadStatus.Disqualified)
                {
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            row.RowNumber,
                            false,
                            null,
                            false,
                            row.ExternalKey,
                            "TERMINAL_STATUS_NOT_ALLOWED",
                            "Status",
                            "Converted or disqualified leads cannot be modified via bulk import."
                        )
                    );
                    continue;
                }

                if (
                    CrmDataExchangeWorkflowHelper.EvaluateLeadImportStatusTransition(
                        row,
                        context,
                        existing,
                        leadPipeline,
                        parsedStatus,
                        parsedDecision,
                        parsedEstimatedValue,
                        currentUser
                    ) is
                    { } wfOutcome
                )
                {
                    outcomes.Add(wfOutcome);
                    continue;
                }

                ApplyFieldMaskUpdate(
                    existing,
                    row,
                    context,
                    title,
                    email,
                    phone,
                    currency,
                    parsedEstimatedValue,
                    parsedStatus,
                    parsedDecision,
                    utcNow
                );
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        true,
                        existing.Id,
                        false,
                        row.ExternalKey,
                        null,
                        null,
                        null
                    )
                );
            }
        }

        await db.SaveChangesAsync(context.CancellationToken);
        return new DataExchangeChunkResult(outcomes, createdCount);
    }

    private static async Task<Dictionary<Guid, CrmLead>> LoadExistingByIdsAsync(
        CRMDbContext db,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context,
        IIdEncryptionService? idEncryption
    )
    {
        var ids = new HashSet<Guid>();
        foreach (var r in rows)
        {
            if (r.ResolvedLookups.TryGetValue("ExternalKey", out var extId) && extId != Guid.Empty)
                ids.Add(extId);
            if (
                CrmDataExchangeHelpers.TryResolveEntityId(
                    r.Values,
                    idEncryption,
                    out var resolvedId
                )
            )
                ids.Add(resolvedId);
        }
        var map = new Dictionary<Guid, CrmLead>();
        foreach (var chunk in ids.Chunk(200))
        {
            var list = chunk.ToList();
            foreach (
                var l in await db
                    .Leads.Where(x =>
                        !x.IsDeleted && x.TenantId == context.TenantId && list.Contains(x.Id)
                    )
                    .ToListAsync(context.CancellationToken)
            )
                map[l.Id] = l;
        }
        return map;
    }

    private static async Task<Dictionary<string, CrmLead>> LoadExistingByEmailAsync(
        CRMDbContext db,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    )
    {
        var emails = rows.Select(r =>
                CrmDataExchangeHelpers.NormalizeEmail(
                    CrmDataExchangeHelpers.GetValue(r.Values, "Email")
                )
            )
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var map = new Dictionary<string, CrmLead>(StringComparer.OrdinalIgnoreCase);
        if (emails.Count == 0)
            return map;

        var emailVariants = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in emails)
        {
            emailVariants.Add(e);
            emailVariants.Add(e.ToLowerInvariant());
            emailVariants.Add(e.ToUpperInvariant());
        }

        foreach (var chunk in emailVariants.Chunk(200))
        {
            var list = chunk.ToList();
            foreach (
                var l in await db
                    .Leads.Where(x =>
                        !x.IsDeleted
                        && x.TenantId == context.TenantId
                        && x.Email != null
                        && list.Contains(x.Email)
                    )
                    .ToListAsync(context.CancellationToken)
            )
            {
                if (!string.IsNullOrWhiteSpace(l.Email))
                    map.TryAdd(l.Email.Trim(), l);
            }
        }

        var unresolved = emails.Where(e => !map.ContainsKey(e)).ToList();
        if (unresolved.Count > 0)
        {
            foreach (
                var chunk in unresolved
                    .Select(e => e.ToLowerInvariant())
                    .Distinct(StringComparer.Ordinal)
                    .Chunk(200)
            )
            {
                var list = chunk.ToList();
                foreach (
                    var l in await db
                        .Leads.Where(x =>
                            !x.IsDeleted
                            && x.TenantId == context.TenantId
                            && x.Email != null
                            && list.Contains(x.Email.ToLower())
                        )
                        .ToListAsync(context.CancellationToken)
                )
                {
                    if (!string.IsNullOrWhiteSpace(l.Email))
                        map.TryAdd(l.Email.Trim(), l);
                }
            }
        }
        return map;
    }
}
