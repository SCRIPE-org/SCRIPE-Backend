using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Handles <see cref="AssignOpportunityOwnerCommand"/> with permission, concurrency, and idempotency checks.
/// </summary>
public sealed partial class AssignOpportunityOwnerCommandHandler
    : IRequestHandler<AssignOpportunityOwnerCommand, Result<CrmOpportunityDto>>
{
    private const string OperationKey = "crm.opportunities.assign";

    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly Core.Application.Abstractions.Crm.ICrmTenantUserLookupReader? _tenantUserLookupReader;
    private readonly Core.Application.Abstractions.Crm.ICrmTenantTeamLookupReader? _tenantTeamLookupReader;
    private readonly ICrmSalesActivityRepository? _activityRepository;
    private readonly INotificationService? _notificationService;

    public AssignOpportunityOwnerCommandHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        Core.Application.Abstractions.Crm.ICrmTenantUserLookupReader? tenantUserLookupReader = null,
        Core.Application.Abstractions.Crm.ICrmTenantTeamLookupReader? tenantTeamLookupReader = null,
        ICrmSalesActivityRepository? activityRepository = null,
        INotificationService? notificationService = null
    )
    {
        _opportunityRepository = opportunityRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _tenantUserLookupReader = tenantUserLookupReader;
        _tenantTeamLookupReader = tenantTeamLookupReader;
        _activityRepository = activityRepository;
        _notificationService = notificationService;
    }

    public async Task<Result<CrmOpportunityDto>> Handle(
        AssignOpportunityOwnerCommand request,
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
            && !_currentUser.HasPermission("crm.records.assign")
            && !_currentUser.HasPermission("crm.opportunities.update")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.records.assign or crm.opportunities.update."
            );
        }

        var decryptedId = _idEncryption.TryDecrypt(request.OpportunityId);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var opportunityId = decryptedId.Value;

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return Error.Validation("CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency key is required.");
        }

        var idempotencyKey = request.IdempotencyKey.Trim();
        if (idempotencyKey.Length is < 8 or > 128)
        {
            return Error.Validation(
                "CRM_IDEMPOTENCY_KEY_INVALID",
                "Idempotency key must be between 8 and 128 characters."
            );
        }

        var idempotencyKeyHash = CrmIdempotencyHelper.ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            OperationKey,
            idempotencyKeyHash,
            ct
        );

        if (existingReceipt != null)
        {
            return await ReplayFromReceiptAsync(
                existingReceipt,
                payloadHash,
                opportunityId,
                tenantId.Value,
                callerUserId.Value,
                ct
            );
        }

        var opportunity = await _opportunityRepository.GetByIdWithTrackingAsync(opportunityId, ct);
        if (opportunity == null || opportunity.IsDeleted || opportunity.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var canAssign = await _visibilityPolicy.CanPerformActionOnRecordAsync(
            opportunity,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            ["crm.records.assign", "crm.opportunities.update"],
            CrmGrantEntityType.Opportunity,
            ct
        );

        if (!canAssign)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion))
        {
            var expectedVersion = request.ExpectedRowVersion.Trim();
            var currentVersion =
                opportunity.RowVersion != null
                    ? Convert.ToBase64String(opportunity.RowVersion)
                    : string.Empty;
            if (!string.Equals(expectedVersion, currentVersion, StringComparison.Ordinal))
            {
                return Error.Conflict(
                    "CRM_CONCURRENCY_CONFLICT",
                    "The opportunity was modified by another operation."
                );
            }
        }

        var decryptedOwner = _idEncryption.TryDecrypt(request.OwnerUserId);
        if (!decryptedOwner.HasValue || decryptedOwner.Value == Guid.Empty)
        {
            return Error.Validation(
                "CRM_INVALID_USER_ID",
                "The specified owner user ID is invalid."
            );
        }

        var ownerErr =
            await CRM.Application.Common.CrmReferenceValidationHelper.ValidateActiveUserAsync(
                _tenantUserLookupReader,
                tenantId.Value,
                decryptedOwner.Value,
                "CRM_INVALID_USER_ID",
                "The specified owner user does not belong to the active workspace or is inactive.",
                ct
            );
        if (ownerErr != null)
        {
            return ownerErr;
        }

        Guid? ownerTeamId = null;
        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            var decryptedTeam = _idEncryption.TryDecrypt(request.OwnerTeamId);
            if (!decryptedTeam.HasValue || decryptedTeam.Value == Guid.Empty)
            {
                return Error.Validation(
                    "CRM_INVALID_TEAM_ID",
                    "The specified owner team ID is invalid."
                );
            }

            var teamErr =
                await CRM.Application.Common.CrmReferenceValidationHelper.ValidateActiveTeamAsync(
                    _tenantTeamLookupReader,
                    tenantId.Value,
                    decryptedTeam.Value,
                    "CRM_INVALID_TEAM_ID",
                    "The specified owner team does not belong to the active workspace or is inactive.",
                    ct
                );
            if (teamErr != null)
            {
                return teamErr;
            }

            ownerTeamId = decryptedTeam.Value;
        }

        var previousOwnerId = opportunity.OwnerUserId;
        var previousTeamId = opportunity.OwnerTeamId;
        var dangerErr = CrmOwnershipTransferGovernanceService.ValidateDangerTransfer(
            previousOwnerId,
            decryptedOwner.Value,
            callerUserId.Value,
            request.AssignmentReason
        );
        if (dangerErr is not null)
            return dangerErr;

        opportunity.OwnerUserId = decryptedOwner.Value;
        opportunity.OwnerTeamId = ownerTeamId;
        opportunity.AdvanceRowVersion();

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        var displayNames = await CrmDisplayNameResolutionHelper.ResolveForOpportunitiesAsync(
            tenantId.Value,
            [opportunity],
            null,
            null,
            null,
            _tenantUserLookupReader,
            _tenantTeamLookupReader,
            ct
        );
        var resolvedDisplay = displayNames.GetValueOrDefault(opportunity.Id);
        var actorDisplay = _currentUser.Username ?? "Manager";
        await CrmOwnershipTransferGovernanceService.RecordOwnershipAuditActivityAsync(
            _activityRepository,
            tenantId.Value,
            "opportunity",
            opportunity.Id,
            opportunity.Id,
            opportunity.LeadId,
            opportunity.AccountId,
            opportunity.PartyId,
            previousOwnerId,
            decryptedOwner.Value,
            previousTeamId,
            ownerTeamId,
            callerUserId.Value,
            actorDisplay,
            resolvedDisplay?.OwnerDisplayName,
            request.AssignmentReason,
            ct
        );
        var dto = CrmOpportunityDtoMapper.MapToDto(
            opportunity,
            restrictedFields,
            _idEncryption,
            isReplay: false,
            resolvedDisplay
        );

        var receipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OperationKey = OperationKey,
            IdempotencyKeyHash = idempotencyKeyHash,
            PayloadHash = payloadHash,
            TargetEntityId = opportunity.Id,
            StatusCode = 200,
            ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(dto),
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
        };

        _idempotencyStore.AddReceipt(receipt);

        var raceResult = await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
            _unitOfWork,
            _idempotencyStore,
            tenantId.Value,
            OperationKey,
            idempotencyKeyHash,
            payloadHash,
            winningReceipt =>
                ReplayFromReceiptAsync(
                    winningReceipt,
                    payloadHash,
                    opportunityId,
                    tenantId.Value,
                    callerUserId.Value,
                    ct
                ),
            ct
        );

        if (raceResult.HasValue)
        {
            return raceResult.Value;
        }

        await CrmOwnershipTransferGovernanceService.DispatchOwnershipTransferNotificationsAsync(
            _notificationService,
            tenantId.Value,
            "opportunity",
            opportunity.Title,
            $"/crm/opportunities/{_idEncryption.Encrypt(opportunity.Id)}",
            idempotencyKeyHash,
            previousOwnerId,
            decryptedOwner.Value,
            callerUserId.Value,
            actorDisplay,
            resolvedDisplay?.OwnerDisplayName,
            request.AssignmentReason,
            ct
        );

        return dto;
    }
}
