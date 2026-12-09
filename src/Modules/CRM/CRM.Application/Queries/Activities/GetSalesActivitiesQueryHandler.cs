using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Activities;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Activities;

/// <summary>
/// Handles <see cref="GetSalesActivitiesQuery"/> with parent D4 visibility verification and FLS masking.
/// </summary>
public sealed partial class GetSalesActivitiesQueryHandler
    : IRequestHandler<GetSalesActivitiesQuery, Result<PagedResult<SalesActivityDto>>>
{
    private readonly ICrmSalesActivityRepository _activityRepository;
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICrmFollowUpTaskService _followUpTaskService;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public GetSalesActivitiesQueryHandler(
        ICrmSalesActivityRepository activityRepository,
        ICrmLeadRepository leadRepository,
        ICrmAccountPartyRefRepository accountRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICrmFollowUpTaskService followUpTaskService,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver
    )
    {
        _activityRepository = activityRepository;
        _leadRepository = leadRepository;
        _accountRepository = accountRepository;
        _opportunityRepository = opportunityRepository;
        _visibilityPolicy = visibilityPolicy;
        _followUpTaskService = followUpTaskService;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<SalesActivityDto>>> Handle(
        GetSalesActivitiesQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        }

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized(
                "NotAuthenticated",
                "An authenticated user context is required."
            );
        }

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.activities.read")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.activities.read."
            );
        }

        // At least one parent filter is strictly required per §9.1 unless IncludeAllVisible is requested
        if (
            !request.IncludeAllVisible
            && string.IsNullOrWhiteSpace(request.LeadId)
            && string.IsNullOrWhiteSpace(request.AccountId)
            && string.IsNullOrWhiteSpace(request.OpportunityId)
        )
        {
            return Error.Validation(
                "CRM_ACTIVITIES_PARENT_REQUIRED",
                "At least one parent filter (leadId, accountId, or opportunityId) must be supplied."
            );
        }

        var callerTeamIds = request.CallerTeamIds ?? Array.Empty<Guid>();
        var activeGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            null,
            ct
        );

        Guid? parentLeadId = null;
        Guid? parentAccountId = null;
        Guid? parentOpportunityId = null;

        if (
            !string.IsNullOrWhiteSpace(request.LeadId)
            || !string.IsNullOrWhiteSpace(request.AccountId)
            || !string.IsNullOrWhiteSpace(request.OpportunityId)
        )
        {
            var verifyResult = await VerifyParentScopesAsync(
                request,
                tenantId.Value,
                callerUserId.Value,
                callerTeamIds,
                activeGrants,
                ct
            );
            if (verifyResult.IsFailure)
            {
                return verifyResult.Error;
            }

            (parentLeadId, parentAccountId, parentOpportunityId) = verifyResult.Value;
        }

        // Query activities
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        IReadOnlyList<CrmSalesActivity> activities;
        int totalCount;

        if (
            request.IncludeAllVisible
            && !parentLeadId.HasValue
            && !parentAccountId.HasValue
            && !parentOpportunityId.HasValue
        )
        {
            var leadGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId.Value,
                callerUserId.Value,
                DateTime.UtcNow,
                CrmGrantEntityType.Lead,
                ct
            ) ?? activeGrants;
            var accountGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId.Value,
                callerUserId.Value,
                DateTime.UtcNow,
                CrmGrantEntityType.Account,
                ct
            ) ?? activeGrants;
            var oppGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId.Value,
                callerUserId.Value,
                DateTime.UtcNow,
                CrmGrantEntityType.Opportunity,
                ct
            ) ?? activeGrants;

            var leadVisibility = _visibilityPolicy.BuildVisibilityPredicate<CrmLead>(
                tenantId.Value,
                callerUserId.Value,
                callerTeamIds,
                leadGrants
            );
            var accountVisibility = _visibilityPolicy.BuildVisibilityPredicate<CrmAccountPartyRef>(
                tenantId.Value,
                callerUserId.Value,
                callerTeamIds,
                accountGrants
            );
            var oppVisibility = _visibilityPolicy.BuildVisibilityPredicate<CrmOpportunity>(
                tenantId.Value,
                callerUserId.Value,
                callerTeamIds,
                oppGrants
            );

            if (leadVisibility != null)
            {
                leadVisibility = CrmViewNarrowingComposer.ApplyNarrowing(
                    leadVisibility,
                    callerUserId.Value,
                    callerTeamIds,
                    leadGrants,
                    _idEncryption,
                    request.Scope,
                    request.OwnerUserId,
                    request.OwnerTeamId
                );
            }

            if (accountVisibility != null)
            {
                accountVisibility = CrmViewNarrowingComposer.ApplyNarrowing(
                    accountVisibility,
                    callerUserId.Value,
                    callerTeamIds,
                    accountGrants,
                    _idEncryption,
                    request.Scope,
                    request.OwnerUserId,
                    request.OwnerTeamId
                );
            }

            if (oppVisibility != null)
            {
                oppVisibility = CrmViewNarrowingComposer.ApplyNarrowing(
                    oppVisibility,
                    callerUserId.Value,
                    callerTeamIds,
                    oppGrants,
                    _idEncryption,
                    request.Scope,
                    request.OwnerUserId,
                    request.OwnerTeamId
                );
            }

            (activities, totalCount) =
                leadVisibility != null && accountVisibility != null && oppVisibility != null
                    ? await FetchVisibleActivitiesPageAsync(
                        page,
                        pageSize,
                        tenantId.Value,
                        callerUserId.Value,
                        leadVisibility,
                        accountVisibility,
                        oppVisibility,
                        request.ActivityKind,
                        request.SortBy,
                        request.SortDirection,
                        ct
                    )
                    : await FetchActivitiesPageAsync(
                        page,
                        pageSize,
                        null,
                        null,
                        null,
                        request.ActivityKind,
                        request.SortBy,
                        request.SortDirection,
                        ct
                    );

            var filtered = activities
                .Where(a =>
                    !a.IsDeleted
                    && a.TenantId == tenantId.Value
                    && (
                        a.LeadId.HasValue
                        || a.AccountId.HasValue
                        || a.OpportunityId.HasValue
                        || a.ActorUserId == callerUserId.Value
                    )
                )
                .ToList();
            if (filtered.Count != activities.Count)
            {
                totalCount = Math.Max(0, totalCount - (activities.Count - filtered.Count));
                activities = filtered;
            }
        }
        else
        {
            (activities, totalCount) = await FetchActivitiesPageAsync(
                page,
                pageSize,
                parentLeadId,
                parentAccountId,
                parentOpportunityId,
                request.ActivityKind,
                request.SortBy,
                request.SortDirection,
                ct
            );

            var tenantScoped = activities
                .Where(a => !a.IsDeleted && a.TenantId == tenantId.Value)
                .ToList();
            if (tenantScoped.Count != activities.Count)
            {
                totalCount = Math.Max(0, totalCount - (activities.Count - tenantScoped.Count));
                activities = tenantScoped;
            }
        }

        // Fetch live WorkItem statuses for follow-up activities
        var workItemIds = activities
            .Where(a => a.WorkItemRefId.HasValue)
            .Select(a => a.WorkItemRefId!.Value)
            .Distinct()
            .ToList();

        IReadOnlyDictionary<Guid, string> workItemStatuses = new Dictionary<Guid, string>();
        if (workItemIds.Count > 0)
        {
            var statusResult = await _followUpTaskService.GetWorkItemStatusesAsync(workItemIds, ct);
            if (statusResult.IsSuccess)
            {
                workItemStatuses = statusResult.Value;
            }
        }

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.activities",
            ct
        );
        var isPiiRestricted =
            restrictedFields.Contains("containsPii", StringComparer.OrdinalIgnoreCase)
            || restrictedFields.Contains("bodyText", StringComparer.OrdinalIgnoreCase);

        var dtos = activities
            .Select(a =>
            {
                var maskedKeys = new List<string>();
                string? bodyText = a.BodyText;

                if (a.ContainsPii && isPiiRestricted)
                {
                    bodyText = null;
                    maskedKeys.Add("bodyText");
                }

                string? workItemStatus = null;
                if (
                    a.WorkItemRefId.HasValue
                    && workItemStatuses.TryGetValue(a.WorkItemRefId.Value, out var s)
                )
                {
                    workItemStatus = s;
                }

                var isComm =
                    a.ActivityKind == SalesActivityKind.CommunicationSent
                    || a.CommunicationRefId.HasValue;

                var model = a.ToModel(_idEncryption, bodyText, workItemStatus);

                return new SalesActivityDto(
                    ActivityId: model.ActivityId,
                    LeadId: model.LeadId,
                    AccountId: model.AccountId,
                    OpportunityId: model.OpportunityId,
                    PartyId: model.PartyId,
                    ActivityKind: a.ActivityKind,
                    Summary: model.Summary,
                    BodyText: model.BodyText,
                    WorkItemRefId: model.WorkItemRefId,
                    WorkItemStatus: model.WorkItemStatus,
                    CommunicationRefId: model.CommunicationRefId,
                    CommunicationDeliveryStatus: model.CommunicationDeliveryStatus,
                    ActorUserId: model.ActorUserId,
                    ActorDisplaySnapshot: model.ActorDisplaySnapshot,
                    OccurredAtUtc: a.OccurredAtUtc,
                    MaskedFieldKeys: maskedKeys
                );
            })
            .ToList();

        return new PagedResult<SalesActivityDto>(dtos, totalCount, page, pageSize);
    }
}
