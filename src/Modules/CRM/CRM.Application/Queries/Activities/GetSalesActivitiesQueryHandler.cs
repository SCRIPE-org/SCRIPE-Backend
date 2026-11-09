using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Activities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Activities;

/// <summary>
/// Handles <see cref="GetSalesActivitiesQuery"/> with parent D4 visibility verification and FLS masking.
/// </summary>
public sealed class GetSalesActivitiesQueryHandler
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

        // At least one parent filter is strictly required per §9.1
        if (
            string.IsNullOrWhiteSpace(request.LeadId)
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

        // 1. Verify Lead parent if supplied
        if (!string.IsNullOrWhiteSpace(request.LeadId))
        {
            var decLeadId = _idEncryption.TryDecrypt(request.LeadId);
            if (!decLeadId.HasValue || decLeadId.Value == Guid.Empty)
            {
                return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified lead does not exist.");
            }

            var lead = await _leadRepository.GetByIdAsync(decLeadId.Value, ct);
            if (lead == null || lead.TenantId != tenantId.Value || lead.IsDeleted)
            {
                return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified lead does not exist.");
            }

            if (
                !_visibilityPolicy.IsVisible(
                    lead,
                    tenantId.Value,
                    callerUserId.Value,
                    callerTeamIds,
                    activeGrants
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
            if (account == null || account.TenantId != tenantId.Value || account.IsDeleted)
            {
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified account does not exist."
                );
            }

            if (
                !_visibilityPolicy.IsVisible(
                    account,
                    tenantId.Value,
                    callerUserId.Value,
                    callerTeamIds,
                    activeGrants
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
            if (opp == null || opp.TenantId != tenantId.Value || opp.IsDeleted)
            {
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified opportunity does not exist."
                );
            }

            if (
                !_visibilityPolicy.IsVisible(
                    opp,
                    tenantId.Value,
                    callerUserId.Value,
                    callerTeamIds,
                    activeGrants
                )
            )
            {
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified opportunity does not exist or is out of scope."
                );
            }

            parentOpportunityId = opp.Id;
        }

        // Query activities
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var (activities, totalCount) = await _activityRepository.GetPagedActivitiesAsync(
            page,
            pageSize,
            leadId: parentLeadId,
            accountId: parentAccountId,
            opportunityId: parentOpportunityId,
            activityKind: request.ActivityKind,
            ct: ct
        );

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

                return new SalesActivityDto(
                    ActivityId: _idEncryption.Encrypt(a.Id),
                    LeadId: a.LeadId.HasValue ? _idEncryption.Encrypt(a.LeadId.Value) : null,
                    AccountId: a.AccountId.HasValue
                        ? _idEncryption.Encrypt(a.AccountId.Value)
                        : null,
                    OpportunityId: a.OpportunityId.HasValue
                        ? _idEncryption.Encrypt(a.OpportunityId.Value)
                        : null,
                    PartyId: a.PartyId.HasValue ? _idEncryption.Encrypt(a.PartyId.Value) : null,
                    ActivityKind: a.ActivityKind,
                    Summary: a.Summary,
                    BodyText: bodyText,
                    WorkItemRefId: a.WorkItemRefId.HasValue
                        ? _idEncryption.Encrypt(a.WorkItemRefId.Value)
                        : null,
                    WorkItemStatus: workItemStatus,
                    CommunicationRefId: isComm
                        ? _idEncryption.Encrypt(a.CommunicationRefId ?? a.Id)
                        : null,
                    CommunicationDeliveryStatus: isComm ? "Sent" : null,
                    ActorUserId: a.ActorUserId.HasValue
                        ? _idEncryption.Encrypt(a.ActorUserId.Value)
                        : null,
                    ActorDisplaySnapshot: a.ActorDisplaySnapshot,
                    OccurredAtUtc: a.OccurredAtUtc,
                    MaskedFieldKeys: maskedKeys
                );
            })
            .ToList();

        return new PagedResult<SalesActivityDto>(dtos, totalCount, page, pageSize);
    }
}
