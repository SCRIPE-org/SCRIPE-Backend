using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Activities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Activities;

/// <summary>
/// Handler for <see cref="CreateActivityFollowUpCommand"/> that creates a linked WorkManagement follow-up task and CRM activity.
/// </summary>
public sealed partial class CreateActivityFollowUpCommandHandler
    : IRequestHandler<CreateActivityFollowUpCommand, Result<FollowUpCreatedResponseDto>>
{
    private const string OperationKey = "crm.activities.create_follow_up";

    private readonly ICrmSalesActivityRepository _activityRepository;
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmAccountContactRefRepository _accountRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICrmFollowUpTaskService _followUpTaskService;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmIdempotencyStore? _idempotencyStore;
    private readonly Core.Application.Abstractions.Crm.ICrmTenantUserLookupReader? _tenantUserLookupReader;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateActivityFollowUpCommandHandler"/> class.
    /// </summary>
    public CreateActivityFollowUpCommandHandler(
        ICrmSalesActivityRepository activityRepository,
        ICrmLeadRepository leadRepository,
        ICrmAccountContactRefRepository accountRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICrmFollowUpTaskService followUpTaskService,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmIdempotencyStore? idempotencyStore = null,
        Core.Application.Abstractions.Crm.ICrmTenantUserLookupReader? tenantUserLookupReader = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _activityRepository = activityRepository;
        _leadRepository = leadRepository;
        _accountRepository = accountRepository;
        _opportunityRepository = opportunityRepository;
        _visibilityPolicy = visibilityPolicy;
        _followUpTaskService = followUpTaskService;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _idempotencyStore = idempotencyStore;
        _tenantUserLookupReader = tenantUserLookupReader;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    /// <summary>
    /// Executes the follow-up task and activity creation workflow.
    /// </summary>
    public async Task<Result<FollowUpCreatedResponseDto>> Handle(
        CreateActivityFollowUpCommand request,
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
            !_currentUser.IsSystemProtectedUser
            && !_currentUser.HasPermission("crm.activities.followup")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.activities.followup."
            );
        }

        if (string.IsNullOrWhiteSpace(request.Title))
        {
            return Error.Validation("CRM_FOLLOWUP_TITLE_REQUIRED", "Follow-up title is required.");
        }

        var trimmedTitle = request.Title.Trim();
        if (trimmedTitle.Length > 200)
        {
            return Error.Validation(
                "CRM_FOLLOWUP_TITLE_TOO_LONG",
                "Follow-up title must be 200 characters or fewer."
            );
        }

        var decActivityId = _idEncryption.TryDecrypt(request.ActivityId);
        if (!decActivityId.HasValue || decActivityId.Value == Guid.Empty)
        {
            return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified activity does not exist.");
        }

        var activity = await _activityRepository.GetByIdAsync(decActivityId.Value, ct);
        if (activity == null || activity.TenantId != tenantId.Value || activity.IsDeleted)
        {
            return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified activity does not exist.");
        }

        var accessError = await ValidateActivityAccessAsync(
            activity,
            tenantId.Value,
            callerUserId.Value,
            ct
        );
        if (accessError != null)
        {
            return accessError;
        }

        var flsErr = await CrmWriteFlsGuard.EnsureAllowedAsync(
            _restrictedFieldsResolver,
            _currentUser,
            request,
            ct
        );
        if (flsErr is not null)
        {
            return flsErr;
        }

        var assigneeUserId = callerUserId.Value;
        if (!string.IsNullOrWhiteSpace(request.AssigneeUserId))
        {
            var decAssigneeId = _idEncryption.TryDecrypt(request.AssigneeUserId);
            if (!decAssigneeId.HasValue || decAssigneeId.Value == Guid.Empty)
            {
                return Error.Validation(
                    "CRM_INVALID_USER_ID",
                    "The specified follow-up assignee ID is invalid."
                );
            }

            var assigneeErr =
                await CRM.Application.Common.CrmReferenceValidationHelper.ValidateActiveUserAsync(
                    _tenantUserLookupReader,
                    tenantId.Value,
                    decAssigneeId.Value,
                    "CRM_INVALID_USER_ID",
                    "The specified follow-up assignee does not belong to the active workspace or is inactive.",
                    ct
                );
            if (assigneeErr != null)
            {
                return assigneeErr;
            }
            assigneeUserId = decAssigneeId.Value;
        }

        string keyHash;
        string payloadHash = IdempotencyFingerprint.ComputeFromFields(
            activity.Id,
            trimmedTitle,
            request.Description,
            assigneeUserId,
            request.DueAtUtc
        );

        if (_idempotencyStore is not null)
        {
            if (
                string.IsNullOrWhiteSpace(request.IdempotencyKey)
                || request.IdempotencyKey.Trim().Length is < 8 or > 128
            )
            {
                return Error.Validation(
                    "CRM_IDEMPOTENCY_KEY_REQUIRED",
                    "A valid Idempotency-Key header (8-128 characters) is required."
                );
            }

            keyHash = CrmIdempotencyHelper.ComputeSha256(request.IdempotencyKey.Trim());
            var existingReceipt = await _idempotencyStore.GetReceiptAsync(
                tenantId.Value,
                OperationKey,
                keyHash,
                ct
            );

            if (existingReceipt is not null)
            {
                if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
                {
                    return CrmIdempotencyHelper.PayloadMismatchError();
                }

                return await BuildReplayResponseAsync(
                    existingReceipt,
                    tenantId.Value,
                    callerUserId.Value,
                    ct
                );
            }
        }
        else
        {
            keyHash = Convert.ToHexStringLower(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes($"{tenantId.Value:N}:{activity.Id:N}:{trimmedTitle}")
                )
            );
        }

        var entityTypeKey =
            activity.LeadId.HasValue ? "crm.lead"
            : activity.AccountId.HasValue ? "crm.account"
            : "crm.opportunity";

        var entityId = activity.LeadId
            ?? activity.AccountId
            ?? activity.OpportunityId
            ?? activity.Id;
        var expectedFollowUpSummary = $"Follow-up scheduled: {trimmedTitle}";

        var existingParentActivities = await _activityRepository.GetActivitiesByParentAsync(
            activity.LeadId,
            activity.AccountId,
            activity.OpportunityId,
            ct
        );

        var existingFollowUp = existingParentActivities?.FirstOrDefault(a =>
            a.TenantId == tenantId.Value
            && !a.IsDeleted
            && a.ActivityKind == SalesActivityKind.FollowUpLinked
            && a.WorkItemRefId.HasValue
            && string.Equals(a.Summary, expectedFollowUpSummary, StringComparison.Ordinal)
        );

        if (existingFollowUp != null && existingFollowUp.WorkItemRefId.HasValue)
        {
            return await BuildResponseFromActivityAsync(
                existingFollowUp,
                callerUserId.Value,
                isReplay: true,
                ct
            );
        }

        return await ExecuteFollowUpCreationAsync(
            activity,
            request,
            trimmedTitle,
            expectedFollowUpSummary,
            entityId,
            entityTypeKey,
            tenantId.Value,
            callerUserId.Value,
            assigneeUserId,
            keyHash,
            payloadHash,
            ct
        );
    }
}
