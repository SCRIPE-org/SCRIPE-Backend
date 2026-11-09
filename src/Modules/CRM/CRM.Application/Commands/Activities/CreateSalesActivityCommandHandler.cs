using AstraFlow.Mediator;
using Core.Application.Abstractions;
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
/// Handler for <see cref="CreateSalesActivityCommand"/> that appends a new commercial activity to the timeline.
/// </summary>
public sealed partial class CreateSalesActivityCommandHandler
    : IRequestHandler<CreateSalesActivityCommand, Result<SalesActivityDto>>
{
    private const string OperationKey = "crm.activities.create";

    private readonly ICrmSalesActivityRepository _activityRepository;
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmIdempotencyStore? _idempotencyStore;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateSalesActivityCommandHandler"/> class.
    /// </summary>
    public CreateSalesActivityCommandHandler(
        ICrmSalesActivityRepository activityRepository,
        ICrmLeadRepository leadRepository,
        ICrmAccountPartyRefRepository accountRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmIdempotencyStore? idempotencyStore = null
    )
    {
        _activityRepository = activityRepository;
        _leadRepository = leadRepository;
        _accountRepository = accountRepository;
        _opportunityRepository = opportunityRepository;
        _visibilityPolicy = visibilityPolicy;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _idempotencyStore = idempotencyStore;
    }

    /// <summary>
    /// Validates parent record visibility and appends the sales activity to the timeline.
    /// </summary>
    public async Task<Result<SalesActivityDto>> Handle(
        CreateSalesActivityCommand request,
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

        string keyHash = string.Empty;
        string payloadHash = string.Empty;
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
            payloadHash = IdempotencyFingerprint.ComputeFromFields(
                request.ActivityKind,
                request.Summary,
                request.BodyText,
                request.LeadId,
                request.AccountId,
                request.OpportunityId,
                request.ContainsPii
            );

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

        if (string.IsNullOrWhiteSpace(request.Summary))
        {
            return Error.Validation(
                "CRM_ACTIVITY_SUMMARY_REQUIRED",
                "Activity summary is required."
            );
        }

        if (request.Summary.Length > 500)
        {
            return Error.Validation(
                "CRM_ACTIVITY_SUMMARY_TOO_LONG",
                "Summary must be 500 characters or fewer."
            );
        }

        if (!Enum.TryParse<SalesActivityKind>(request.ActivityKind, true, out var kind))
        {
            return Error.Validation(
                "CRM_ACTIVITY_INVALID_KIND",
                $"Unknown activity kind '{request.ActivityKind}'. Must be Note, CallLog, or MeetingLog."
            );
        }

        if (
            string.IsNullOrWhiteSpace(request.LeadId)
            && string.IsNullOrWhiteSpace(request.AccountId)
            && string.IsNullOrWhiteSpace(request.OpportunityId)
        )
        {
            return Error.Validation(
                "CRM_ACTIVITY_PARENT_REQUIRED",
                "At least one parent record (leadId, accountId, or opportunityId) must be supplied."
            );
        }

        var activeGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            null,
            ct
        );

        Guid? parentLeadId = null;
        Guid? parentAccountId = null;
        Guid? parentOppId = null;
        Guid? linkedPartyId = null;

        if (!string.IsNullOrWhiteSpace(request.LeadId))
        {
            var decLeadId = _idEncryption.TryDecrypt(request.LeadId);
            if (!decLeadId.HasValue || decLeadId.Value == Guid.Empty)
                return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified lead does not exist.");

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
                    Array.Empty<Guid>(),
                    activeGrants
                )
            )
            {
                return Error.Forbidden(
                    "CRM_ACCESS_DENIED",
                    "You do not have permission to log activities on this lead."
                );
            }

            parentLeadId = lead.Id;
            linkedPartyId = lead.OrganizationPartyId ?? lead.PersonPartyId;
        }

        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var decAccountId = _idEncryption.TryDecrypt(request.AccountId);
            if (!decAccountId.HasValue || decAccountId.Value == Guid.Empty)
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified account does not exist."
                );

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
                    Array.Empty<Guid>(),
                    activeGrants
                )
            )
            {
                return Error.Forbidden(
                    "CRM_ACCESS_DENIED",
                    "You do not have permission to log activities on this account."
                );
            }

            parentAccountId = account.Id;
            linkedPartyId ??= account.PartyId;
        }

        if (!string.IsNullOrWhiteSpace(request.OpportunityId))
        {
            var decOppId = _idEncryption.TryDecrypt(request.OpportunityId);
            if (!decOppId.HasValue || decOppId.Value == Guid.Empty)
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified opportunity does not exist."
                );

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
                    Array.Empty<Guid>(),
                    activeGrants
                )
            )
            {
                return Error.Forbidden(
                    "CRM_ACCESS_DENIED",
                    "You do not have permission to log activities on this opportunity."
                );
            }

            parentOppId = opp.Id;
            linkedPartyId ??= opp.PartyId;
        }

        var actorDisplayName = _currentUser.Username ?? "CRM User";
        var utcNow = DateTime.UtcNow;
        var occurredAt = request.OccurredAtUtc ?? utcNow;

        var activity = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            LeadId = parentLeadId,
            AccountId = parentAccountId,
            OpportunityId = parentOppId,
            PartyId = linkedPartyId,
            ActivityKind = kind,
            Summary = request.Summary.Trim(),
            BodyText = request.BodyText?.Trim(),
            CommunicationRefId =
                kind == SalesActivityKind.CommunicationSent ? Guid.NewGuid() : null,
            ContainsPii = request.ContainsPii,
            ActorUserId = callerUserId.Value,
            ActorDisplaySnapshot = actorDisplayName,
            OccurredAtUtc = occurredAt,
            IsActive = true,
        };

        await _activityRepository.AddAsync(activity, ct);

        var dto = MapToDto(activity, callerUserId.Value, isReplay: false);

        if (_idempotencyStore is not null)
        {
            var receipt = new CrmIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                OperationKey = OperationKey,
                IdempotencyKeyHash = keyHash,
                PayloadHash = payloadHash,
                TargetEntityId = activity.Id,
                StatusCode = 201,
                ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(dto),
                ExpiresAtUtc = utcNow.AddHours(24),
                ReplayCount = 0,
            };
            _idempotencyStore.AddReceipt(receipt);
        }

        var (savedPrimary, winningReceipt, raceError) =
            await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
                _unitOfWork,
                _idempotencyStore,
                tenantId.Value,
                OperationKey,
                keyHash,
                payloadHash,
                ct
            );

        if (!savedPrimary)
        {
            if (raceError is not null)
                return raceError;

            if (winningReceipt is not null)
                return await BuildReplayResponseAsync(
                    winningReceipt,
                    tenantId.Value,
                    callerUserId.Value,
                    ct
                );
        }

        return dto;
    }
}
