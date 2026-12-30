using System.Linq.Expressions;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Queries.Activities;

/// <summary>
/// Partial implementation of <see cref="GetSalesActivitiesQueryHandler"/> providing parent scope verification and visibility checks.
/// </summary>
public sealed partial class GetSalesActivitiesQueryHandler
{
    private async Task<
        Result<(Guid? LeadId, Guid? AccountId, Guid? OpportunityId)>
    > VerifyParentScopesAsync(
        GetSalesActivitiesQuery request,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerTeamIds,
        DateTime utcNow,
        CrmActiveGrants fallbackGrants,
        CancellationToken ct
    )
    {
        Guid? parentLeadId = null;
        Guid? parentAccountId = null;
        Guid? parentOpportunityId = null;

        // 1. Verify Lead parent if supplied
        if (!string.IsNullOrWhiteSpace(request.LeadId))
        {
            var decLeadId = _idEncryption.TryDecrypt(request.LeadId);
            if (!decLeadId.HasValue || decLeadId.Value == Guid.Empty)
            {
                return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified lead does not exist.");
            }

            var lead = await _leadRepository.GetByIdAsync(decLeadId.Value, ct);
            if (lead == null || lead.TenantId != tenantId || lead.IsDeleted)
            {
                return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified lead does not exist.");
            }

            var leadGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId,
                callerUserId,
                utcNow,
                CrmGrantEntityType.Lead,
                ct
            ) ?? fallbackGrants;

            if (
                !_visibilityPolicy.IsVisible(
                    lead,
                    tenantId,
                    callerUserId,
                    callerTeamIds,
                    leadGrants
                )
            )
            {
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified lead does not exist or is out of scope."
                );
            }

            parentLeadId = lead.Id;
        }

        // 2. Verify Account parent if supplied
        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var decAccountId = _idEncryption.TryDecrypt(request.AccountId);
            if (!decAccountId.HasValue || decAccountId.Value == Guid.Empty)
            {
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified account does not exist."
                );
            }

            var account = await _accountRepository.GetByIdAsync(decAccountId.Value, ct);
            if (account == null || account.TenantId != tenantId || account.IsDeleted)
            {
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified account does not exist."
                );
            }

            var accountGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId,
                callerUserId,
                utcNow,
                CrmGrantEntityType.Account,
                ct
            ) ?? fallbackGrants;

            if (
                !_visibilityPolicy.IsVisible(
                    account,
                    tenantId,
                    callerUserId,
                    callerTeamIds,
                    accountGrants
                )
            )
            {
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified account does not exist or is out of scope."
                );
            }

            parentAccountId = account.Id;
        }

        // 3. Verify Opportunity parent if supplied
        if (!string.IsNullOrWhiteSpace(request.OpportunityId))
        {
            var decOppId = _idEncryption.TryDecrypt(request.OpportunityId);
            if (!decOppId.HasValue || decOppId.Value == Guid.Empty)
            {
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified opportunity does not exist."
                );
            }

            var opp = await _opportunityRepository.GetByIdAsync(decOppId.Value, ct);
            if (opp == null || opp.TenantId != tenantId || opp.IsDeleted)
            {
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified opportunity does not exist."
                );
            }

            var oppGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId,
                callerUserId,
                utcNow,
                CrmGrantEntityType.Opportunity,
                ct
            ) ?? fallbackGrants;

            if (!_visibilityPolicy.IsVisible(opp, tenantId, callerUserId, callerTeamIds, oppGrants))
            {
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified opportunity does not exist or is out of scope."
                );
            }

            parentOpportunityId = opp.Id;
        }

        return (parentLeadId, parentAccountId, parentOpportunityId);
    }

    private Task<(IReadOnlyList<CrmSalesActivity> Items, int TotalCount)> FetchActivitiesPageAsync(
        int page,
        int pageSize,
        Guid? leadId,
        Guid? accountId,
        Guid? opportunityId,
        SalesActivityKind? activityKind,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct
    )
    {
        var hasSortParams =
            !string.IsNullOrWhiteSpace(sortBy) || !string.IsNullOrWhiteSpace(sortDirection);

        return hasSortParams
            ? _activityRepository.GetPagedActivitiesAsync(
                page,
                pageSize,
                leadId,
                accountId,
                opportunityId,
                activityKind,
                sortBy,
                sortDirection,
                ct
            )
            : _activityRepository.GetPagedActivitiesAsync(
                page,
                pageSize,
                leadId,
                accountId,
                opportunityId,
                activityKind,
                ct
            );
    }

    private Task<(
        IReadOnlyList<CrmSalesActivity> Items,
        int TotalCount
    )> FetchVisibleActivitiesPageAsync(
        int page,
        int pageSize,
        Guid tenantId,
        Guid callerUserId,
        Expression<Func<CrmLead, bool>> leadVisibility,
        Expression<Func<CrmAccountContactRef, bool>> accountVisibility,
        Expression<Func<CrmOpportunity, bool>> oppVisibility,
        SalesActivityKind? activityKind,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct
    )
    {
        var hasSortParams =
            !string.IsNullOrWhiteSpace(sortBy) || !string.IsNullOrWhiteSpace(sortDirection);

        return hasSortParams
            ? _activityRepository.GetPagedVisibleActivitiesAsync(
                page,
                pageSize,
                tenantId,
                callerUserId,
                leadVisibility,
                accountVisibility,
                oppVisibility,
                activityKind,
                sortBy,
                sortDirection,
                ct
            )
            : _activityRepository.GetPagedVisibleActivitiesAsync(
                page,
                pageSize,
                tenantId,
                callerUserId,
                leadVisibility,
                accountVisibility,
                oppVisibility,
                activityKind,
                ct
            );
    }
}
