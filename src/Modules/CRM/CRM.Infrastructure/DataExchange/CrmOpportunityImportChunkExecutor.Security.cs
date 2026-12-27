using Core.Application.DataExchange;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Account and Lead visibility validation helper for <see cref="CrmOpportunityImportChunkExecutor"/>.
/// </summary>
internal static partial class CrmOpportunityImportChunkExecutor
{
    private static async Task<(
        bool Success,
        Guid? AccountId,
        Guid? LeadId,
        Guid? CanonicalContactId,
        DataExchangeRowOutcome? ErrorOutcome
    )> TryResolveVisibleAccountAndLeadAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        bool enforceVisibility,
        Guid callerUserId,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        Dictionary<CrmGrantEntityType, CrmActiveGrants> grantCache,
        Dictionary<Guid, CrmAccountContactRef> accountMap,
        Dictionary<Guid, CrmLead> leadMap
    )
    {
        Guid? accountId =
            row.ResolvedLookups.TryGetValue("Account", out var aid) && aid != Guid.Empty
                ? aid
                : null;
        if (
            !accountId.HasValue
            && CrmDataExchangeHelpers.GetValue(row.Values, "Account") is { } rawAcc
        )
        {
            return (
                false,
                null,
                null,
                null,
                new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "LOOKUP_NOT_FOUND",
                    "Account",
                    $"Account '{rawAcc}' was not found."
                )
            );
        }

        Guid? canonicalContactId = null;
        if (accountId.HasValue)
        {
            if (!accountMap.TryGetValue(accountId.Value, out var accountRef))
            {
                return (
                    false,
                    null,
                    null,
                    null,
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "LOOKUP_NOT_FOUND",
                        "Account",
                        "Referenced account does not belong to the target tenant."
                    )
                );
            }

            if (
                enforceVisibility
                && !await CrmDataExchangeSecurityHelper.IsRecordVisibleAsync(
                    accountRef,
                    context.TenantId,
                    callerUserId,
                    visibilityPolicy!,
                    CrmGrantEntityType.Account,
                    grantCache,
                    context.CancellationToken
                )
            )
            {
                return (
                    false,
                    null,
                    null,
                    null,
                    CrmDataExchangeSecurityHelper.CreateVisibilityDeniedOutcome(
                        row,
                        "Account",
                        "Referenced account is outside caller visibility scope."
                    )
                );
            }

            canonicalContactId = accountRef.CanonicalContactId;
        }

        Guid? leadId =
            row.ResolvedLookups.TryGetValue("Lead", out var lid) && lid != Guid.Empty ? lid : null;
        if (!leadId.HasValue && CrmDataExchangeHelpers.GetValue(row.Values, "Lead") is { } rawLead)
        {
            return (
                false,
                null,
                null,
                null,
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
        }

        if (leadId.HasValue)
        {
            if (!leadMap.TryGetValue(leadId.Value, out var leadRef))
            {
                return (
                    false,
                    null,
                    null,
                    null,
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "LOOKUP_NOT_FOUND",
                        "Lead",
                        "Referenced lead does not belong to the target tenant."
                    )
                );
            }

            if (
                enforceVisibility
                && !await CrmDataExchangeSecurityHelper.IsRecordVisibleAsync(
                    leadRef,
                    context.TenantId,
                    callerUserId,
                    visibilityPolicy!,
                    CrmGrantEntityType.Lead,
                    grantCache,
                    context.CancellationToken
                )
            )
            {
                return (
                    false,
                    null,
                    null,
                    null,
                    CrmDataExchangeSecurityHelper.CreateVisibilityDeniedOutcome(
                        row,
                        "Lead",
                        "Referenced lead is outside caller visibility scope."
                    )
                );
            }
        }

        return (true, accountId, leadId, canonicalContactId, null);
    }
}
