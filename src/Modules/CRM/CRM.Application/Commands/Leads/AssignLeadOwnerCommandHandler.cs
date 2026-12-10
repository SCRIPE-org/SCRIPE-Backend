using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Handles assigning owner user or team to a CRM lead with optimistic concurrency,
/// durable idempotency, and D4 RLS.
/// </summary>
public sealed class AssignLeadOwnerCommandHandler
    : IRequestHandler<AssignLeadOwnerCommand, Result<CrmLeadDto>>
{
    public const string OperationKey = "crm.leads.assign_owner";

    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmIdempotencyStore? _idempotencyStore;
    private readonly ICrmTenantUserLookupReader? _tenantUserLookupReader;
    private readonly ICrmTenantTeamLookupReader? _tenantTeamLookupReader;
    private readonly ICrmSalesActivityRepository? _activityRepository;
    private readonly INotificationService? _notificationService;

    public AssignLeadOwnerCommandHandler(
        ICrmLeadRepository leadRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmIdempotencyStore? idempotencyStore = null,
        ICrmTenantUserLookupReader? tenantUserLookupReader = null,
        ICrmTenantTeamLookupReader? tenantTeamLookupReader = null,
        ICrmSalesActivityRepository? activityRepository = null,
        INotificationService? notificationService = null
    )
    {
        _leadRepository = leadRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _idempotencyStore = idempotencyStore;
        _tenantUserLookupReader = tenantUserLookupReader;
        _tenantTeamLookupReader = tenantTeamLookupReader;
        _activityRepository = activityRepository;
        _notificationService = notificationService;
    }

    public async Task<Result<CrmLeadDto>> Handle(
        AssignLeadOwnerCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
            return Error.Unauthorized(
                "NotAuthenticated",
                "An authenticated user context is required."
            );

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.records.assign")
            && !_currentUser.HasPermission("crm.leads.update")
        )
            return Error.Forbidden("Forbidden", "You do not have permission to assign leads.");

        var resolved = await AssignLeadOwnerValidationHelper.ValidateAndResolveTargetsAsync(
            request,
            tenantId.Value,
            _idEncryption,
            _tenantUserLookupReader,
            _tenantTeamLookupReader,
            ct
        );
        if (resolved.IsFailure)
            return resolved.Error;

        var (leadId, ownerUserId, teamId) = resolved.Value;
        var keyHash = string.Empty;
        var payloadHash = string.Empty;
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var trimmedKey = request.IdempotencyKey.Trim();
            if (trimmedKey.Length > 255)
                return Error.Validation(
                    "CRM_VALIDATION_FAILED",
                    "IdempotencyKey cannot exceed 255 characters."
                );

            keyHash = CrmIdempotencyHelper.ComputeSha256(trimmedKey);
            payloadHash = AssignLeadOwnerValidationHelper.ComputePayloadHash(
                leadId,
                ownerUserId,
                teamId,
                request
            );

            if (_idempotencyStore is not null)
            {
                var existingReceipt = await _idempotencyStore.GetReceiptAsync(
                    tenantId.Value,
                    OperationKey,
                    keyHash,
                    ct
                );
                if (existingReceipt is not null)
                {
                    if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
                        return CrmIdempotencyHelper.PayloadMismatchError();

                    return await RehydrateReplayResponseAsync(existingReceipt, leadId, ct);
                }
            }
        }

        var lead = await _leadRepository.GetByIdAsync(leadId, ct);
        if (lead == null || lead.IsDeleted || lead.TenantId != tenantId.Value)
            return Error.NotFound("NotFound", "Lead was not found.");

        var canAssign = await _visibilityPolicy.CanPerformActionOnRecordAsync(
            lead,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            ["crm.records.assign", "crm.leads.update"],
            CrmGrantEntityType.Lead,
            ct
        );
        if (!canAssign)
            return Error.NotFound("NotFound", "Lead was not found.");

        if (string.IsNullOrWhiteSpace(request.ExpectedRowVersion))
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "ExpectedRowVersion is required for concurrency control."
            );

        var currentBase64 =
            lead.RowVersion != null ? Convert.ToBase64String(lead.RowVersion) : string.Empty;
        if (!string.Equals(currentBase64, request.ExpectedRowVersion, StringComparison.Ordinal))
            return Error.Conflict(
                "CRM_CONCURRENCY_CONFLICT",
                "The lead was modified by another operation."
            );

        var previousOwnerId = lead.OwnerUserId;
        var previousTeamId = lead.OwnerTeamId;
        var dangerErr = CrmOwnershipTransferGovernanceService.ValidateDangerTransfer(
            previousOwnerId,
            ownerUserId,
            callerUserId.Value,
            request.AssignmentReason
        );
        if (dangerErr is not null)
            return dangerErr;

        lead.AssignOwner(ownerUserId, teamId);
        lead.RowVersion = Guid.NewGuid().ToByteArray();

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        var displayNames = await CrmDisplayNameResolutionHelper.ResolveForLeadsAsync(
            tenantId.Value,
            [lead],
            null,
            null,
            _tenantUserLookupReader,
            _tenantTeamLookupReader,
            ct
        );
        var resolvedDisplay = displayNames.GetValueOrDefault(lead.Id);
        var actorDisplay = _currentUser.Username ?? "Manager";
        var leadLabel = !string.IsNullOrWhiteSpace(lead.Title)
            ? lead.Title
            : $"{lead.FirstName} {lead.LastName}".Trim();
        await CrmOwnershipTransferGovernanceService.RecordOwnershipAuditActivityAsync(
            _activityRepository,
            tenantId.Value,
            "lead",
            lead.Id,
            null,
            lead.Id,
            lead.AccountId,
            lead.VerifiedPartyId ?? lead.OrganizationPartyId ?? lead.PersonPartyId,
            previousOwnerId,
            ownerUserId,
            previousTeamId,
            teamId,
            callerUserId.Value,
            actorDisplay,
            resolvedDisplay?.OwnerDisplayName,
            request.AssignmentReason,
            ct
        );
        var responseDto = CrmLeadDtoMapper.MapToDto(
            lead,
            restrictedFields,
            _idEncryption,
            isReplay: false,
            resolvedDisplay
        );

        if (!string.IsNullOrEmpty(keyHash) && _idempotencyStore is not null)
        {
            var replayDto = CrmLeadDtoMapper.MapToDto(
                lead,
                restrictedFields,
                _idEncryption,
                isReplay: true,
                resolvedDisplay
            );
            _idempotencyStore.AddReceipt(
                new CrmIdempotencyReceipt
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    OperationKey = OperationKey,
                    IdempotencyKeyHash = keyHash,
                    PayloadHash = payloadHash,
                    TargetEntityId = lead.Id,
                    StatusCode = 200,
                    ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(replayDto),
                    ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
                    ReplayCount = 0,
                }
            );
        }

        var raceOutcome = await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
            _unitOfWork,
            _idempotencyStore,
            tenantId.Value,
            OperationKey,
            keyHash,
            payloadHash,
            winningReceipt => RehydrateReplayResponseAsync(winningReceipt, leadId, ct),
            ct
        );

        if (raceOutcome.HasValue)
            return raceOutcome.Value;

        var correlation = !string.IsNullOrEmpty(keyHash)
            ? keyHash
            : $"{lead.Id:N}:{Convert.ToHexString(lead.RowVersion ?? Array.Empty<byte>())}";
        await CrmOwnershipTransferGovernanceService.DispatchOwnershipTransferNotificationsAsync(
            _notificationService,
            tenantId.Value,
            "lead",
            string.IsNullOrWhiteSpace(leadLabel) ? "Lead" : leadLabel,
            $"/crm/leads/{_idEncryption.Encrypt(lead.Id)}",
            correlation,
            previousOwnerId,
            ownerUserId,
            callerUserId.Value,
            actorDisplay,
            resolvedDisplay?.OwnerDisplayName,
            request.AssignmentReason,
            ct
        );

        return responseDto;
    }

    private async Task<Result<CrmLeadDto>> RehydrateReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        Guid fallbackLeadId,
        CancellationToken ct
    )
    {
        if (_idempotencyStore is not null)
            await _idempotencyStore.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);

        var cachedDto = CrmIdempotencyHelper.TryDeserializeSnapshot<CrmLeadDto>(
            receipt.ResponsePayloadJson
        );
        if (cachedDto is not null)
            return Result.Replay(cachedDto with { IsReplay = true });

        var existingLead = await _leadRepository.GetByIdAsync(
            receipt.TargetEntityId ?? fallbackLeadId,
            ct
        );
        if (existingLead is null)
            return Error.NotFound("NotFound", "Lead was not found.");

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        return Result.Replay(
            CrmLeadDtoMapper.MapToDto(existingLead, restrictedFields, _idEncryption, isReplay: true)
        );
    }
}
