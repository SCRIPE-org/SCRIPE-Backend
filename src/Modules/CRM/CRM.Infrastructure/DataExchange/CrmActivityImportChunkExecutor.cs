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
/// Chunk import executor for <see cref="CrmActivityDataExchangeProvider"/>.
/// </summary>
internal static class CrmActivityImportChunkExecutor
{
    public static async ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
        CRMDbContext db,
        IFeatureChecker? featureChecker,
        HashSet<SalesActivityKind> allowedImportKinds,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context,
        ICurrentUser? currentUser = null,
        ICrmRecordVisibilityPolicy? visibilityPolicy = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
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
                "crm.activities",
                CrmExportVisibilityHelper.ActivityAliases,
                context.CancellationToken
            );
        var grantCache = new Dictionary<CrmGrantEntityType, CrmActiveGrants>();

        var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
        if (
            featureChecker is not null
            && !await featureChecker.IsEnabledAsync(
                context.TenantId,
                "CRM.Activities.Enabled",
                context.CancellationToken
            )
        )
        {
            foreach (var r in rows)
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        r.RowNumber,
                        false,
                        null,
                        false,
                        r.ExternalKey,
                        "CRM_ACTIVITIES_DISABLED",
                        "ActivityKind",
                        "CRM Activities feature (CRM.Activities.Enabled) is disabled for this tenant."
                    )
                );
            return new DataExchangeChunkResult(outcomes, 0);
        }

        var (accounts, leads, opps) =
            await CrmDataExchangeSecurityHelper.LoadActivityParentMapsAsync(
                db,
                rows,
                context.TenantId,
                context.CancellationToken
            );

        var createdCount = 0;
        foreach (var row in rows)
        {
            if (
                CrmDataExchangeSecurityHelper.FindRestrictedWriteColumn(
                    row,
                    context,
                    isExistingRecord: false,
                    expandedRestricted,
                    CrmDataExchangeSecurityHelper.ActivityWriteFieldRules
                ) is
                { } restrictedCol
            )
            {
                outcomes.Add(
                    CrmDataExchangeSecurityHelper.CreateFieldRestrictedOutcome(
                        row,
                        restrictedCol,
                        "crm.activities"
                    )
                );
                continue;
            }
            var summary = CrmDataExchangeHelpers.GetValue(row.Values, "Summary");
            var kindStr = CrmDataExchangeHelpers.GetValue(row.Values, "ActivityKind");
            if (
                string.IsNullOrWhiteSpace(summary)
                || !CrmDataExchangeHelpers.TryResolveEnum<SalesActivityKind>(kindStr, out var kind)
                || !allowedImportKinds.Contains(kind)
            )
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "VALIDATION_FAILED",
                        "Summary",
                        "Valid Summary and ActivityKind are required."
                    )
                );
                continue;
            }

            var rawAccount = CrmDataExchangeHelpers.GetValue(row.Values, "Account");
            var rawLead = CrmDataExchangeHelpers.GetValue(row.Values, "Lead");
            var rawOpportunity = CrmDataExchangeHelpers.GetValue(row.Values, "Opportunity");

            Guid? accountId =
                row.ResolvedLookups.TryGetValue("Account", out var aid) && aid != Guid.Empty
                    ? aid
                    : null;
            Guid? leadId =
                row.ResolvedLookups.TryGetValue("Lead", out var lid) && lid != Guid.Empty
                    ? lid
                    : null;
            Guid? oppId =
                row.ResolvedLookups.TryGetValue("Opportunity", out var oid) && oid != Guid.Empty
                    ? oid
                    : null;

            if (rawAccount is not null && !accountId.HasValue)
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "LOOKUP_NOT_FOUND",
                        "Account",
                        $"Account '{rawAccount}' was not found."
                    )
                );
                continue;
            }
            if (rawLead is not null && !leadId.HasValue)
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "LOOKUP_NOT_FOUND",
                        "Lead",
                        $"Lead '{rawLead}' was not found."
                    )
                );
                continue;
            }
            if (rawOpportunity is not null && !oppId.HasValue)
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "LOOKUP_NOT_FOUND",
                        "Opportunity",
                        $"Opportunity '{rawOpportunity}' was not found."
                    )
                );
                continue;
            }
            if (!accountId.HasValue && !leadId.HasValue && !oppId.HasValue)
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "LOOKUP_NOT_FOUND",
                        "Account",
                        "At least one referenced parent (Account, Lead, or Opportunity) could not be resolved."
                    )
                );
                continue;
            }

            var parentOutcome = await CrmDataExchangeSecurityHelper.ValidateActivityParentsAsync(
                row,
                context.TenantId,
                enforceVisibility,
                callerUserId,
                visibilityPolicy,
                grantCache,
                accounts,
                leads,
                opps,
                accountId,
                leadId,
                oppId,
                context.CancellationToken
            );
            if (parentOutcome is not null)
            {
                outcomes.Add(parentOutcome);
                continue;
            }

            var occurredAt = DateTime.UtcNow;
            if (CrmDataExchangeHelpers.GetValue(row.Values, "OccurredAtUtc") is { } dtRaw)
            {
                if (
                    !CrmDataExchangeHelpers.TryParseUtcDateTime(
                        dtRaw,
                        context.TimeZoneId,
                        out var parsedDt
                    )
                )
                {
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            row.RowNumber,
                            false,
                            null,
                            false,
                            row.ExternalKey,
                            "INVALID_DATETIME",
                            "OccurredAtUtc",
                            $"OccurredAtUtc '{dtRaw}' is not a valid date/time."
                        )
                    );
                    continue;
                }
                occurredAt = parsedDt;
            }

            var containsPii = false;
            if (CrmDataExchangeHelpers.GetValue(row.Values, "ContainsPii") is { } piiRaw)
            {
                if (!CrmDataExchangeHelpers.TryParseBool(piiRaw, out var piiVal))
                {
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            row.RowNumber,
                            false,
                            null,
                            false,
                            row.ExternalKey,
                            "INVALID_BOOLEAN",
                            "ContainsPii",
                            "ContainsPii must be true or false."
                        )
                    );
                    continue;
                }
                containsPii = piiVal;
            }

            Guid? canonicalContactId =
                accountId.HasValue && accounts.TryGetValue(accountId.Value, out var accRef)
                    ? accRef.CanonicalContactId
                    : null;
            var activity = new CrmSalesActivity
            {
                Id = Guid.NewGuid(),
                TenantId = context.TenantId,
                LeadId = leadId,
                AccountId = accountId,
                CanonicalContactId = canonicalContactId,
                OpportunityId = oppId,
                ActivityKind = kind,
                Summary = summary,
                BodyText = CrmDataExchangeHelpers.GetValue(row.Values, "BodyText"),
                ContainsPii = containsPii,
                ActorUserId = context.ActorUserId,
                ActorDisplaySnapshot = "Data Exchange Studio",
                OccurredAtUtc = occurredAt,
                IsActive = true,
                IsDeleted = false,
            };

            await db.SalesActivities.AddAsync(activity, context.CancellationToken);
            createdCount++;
            outcomes.Add(
                new DataExchangeRowOutcome(
                    row.RowNumber,
                    true,
                    activity.Id,
                    true,
                    row.ExternalKey,
                    null,
                    null,
                    null
                )
            );
        }

        await db.SaveChangesAsync(context.CancellationToken);
        return new DataExchangeChunkResult(outcomes, createdCount);
    }
}
