using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Handles <see cref="UpdateOpportunityCommand"/> with optimistic concurrency, exit-gate integrity checks, and idempotency.
/// </summary>
public sealed partial class UpdateOpportunityCommandHandler
    : IRequestHandler<UpdateOpportunityCommand, Result<CrmOpportunityDto>>
{
    private const string OperationKey = "crm.opportunities.update";

    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICrmAccountContactRefRepository _accountContactRefRepository;
    private readonly ICrmContactOperationCorrelationRepository _correlationRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly Core.Application.Abstractions.Crm.ICrmContactDirectoryReadService? _contactReadService;

    public UpdateOpportunityCommandHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmPipelineRepository pipelineRepository,
        ICrmAccountContactRefRepository accountContactRefRepository,
        ICrmContactOperationCorrelationRepository correlationRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        Core.Application.Abstractions.Crm.ICrmContactDirectoryReadService? contactReadService = null
    )
    {
        _opportunityRepository = opportunityRepository;
        _pipelineRepository = pipelineRepository;
        _accountContactRefRepository = accountContactRefRepository;
        _correlationRepository = correlationRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _contactReadService = contactReadService;
    }

    public async Task<Result<CrmOpportunityDto>> Handle(
        UpdateOpportunityCommand request,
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
            && !_currentUser.HasPermission("crm.opportunities.update")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.opportunities.update."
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

        var canUpdate = await _visibilityPolicy.CanPerformActionOnRecordAsync(
            opportunity,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            ["crm.opportunities.update"],
            CrmGrantEntityType.Opportunity,
            ct
        );

        if (!canUpdate)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var (flsError, isTargetCloseDateRestricted) = await ValidateWriteFieldRestrictionsAsync(
            request,
            ct
        );
        if (flsError is not null)
        {
            return flsError;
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

        if (opportunity.IsClosed)
        {
            return Error.Validation(
                "CRM_OPPORTUNITY_CLOSED",
                "Cannot update a closed opportunity."
            );
        }

        if (request.Title is not null && string.IsNullOrWhiteSpace(request.Title))
        {
            return Error.Validation("CRM_VALIDATION_FAILED", "Title is required.");
        }

        if (request.EstimatedAmount is < 0m)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "Estimated amount cannot be negative."
            );
        }

        if (request.CurrencyCode is not null && request.CurrencyCode.Trim().Length != 3)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "Currency code must be a 3-character ISO code."
            );
        }

        if (request.TargetCloseDate.HasValue && request.TargetCloseDate.Value.Year <= 1900)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "Target close date must be a valid calendar date."
            );
        }

        var effectiveTitle = request.Title is not null ? request.Title.Trim() : opportunity.Title;
        var effectiveEstimatedAmount = request.EstimatedAmount ?? opportunity.EstimatedAmount;
        var effectiveCurrencyCode = request.CurrencyCode is not null
            ? request.CurrencyCode.Trim().ToUpperInvariant()
            : opportunity.CurrencyCode;
        var effectiveTargetCloseDate = isTargetCloseDateRestricted
            ? opportunity.TargetCloseDate
            : request.TargetCloseDate;
        var effectiveDealKind = request.DealKind ?? opportunity.DealKind;

        var pipeline = await _pipelineRepository.GetByIdWithStagesAsync(opportunity.PipelineId, ct)
            ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct);

        var contactGateStage = pipeline
            .Stages.OrderBy(s => s.SortOrder)
            .FirstOrDefault(s => s.RequiresVerifiedContact());
        var currentStage = pipeline.Stages.FirstOrDefault(s => s.StageKey == opportunity.StageKey);

        var traversedExitFields = CollectTraversedExitFields(pipeline, currentStage);

        var requiresContactInCurrentStage =
            (currentStage?.RequiresVerifiedContact(contactGateStage?.SortOrder) ?? false)
            || traversedExitFields.Contains("canonicalContactId");

        var (newAccountId, newContactId, linkError) = await ResolveAccountAndContactLinksAsync(
            request,
            opportunity,
            requiresContactInCurrentStage,
            tenantId.Value,
            ct
        );
        if (linkError is not null)
        {
            return linkError;
        }

        var lockError = ValidateStageLockedFields(
            opportunity,
            pipeline,
            currentStage,
            request,
            newAccountId,
            newContactId,
            isTargetCloseDateRestricted
        );
        if (lockError is not null)
        {
            return lockError;
        }

        if (traversedExitFields.Contains("estimatedAmount") && effectiveEstimatedAmount <= 0m)
        {
            return Error.Validation(
                "CRM_STAGE_EXIT_FIELD_REQUIRED",
                "Estimated Deal Amount (> 0) cannot be cleared after exiting a stage that requires it."
            );
        }

        if (traversedExitFields.Contains("targetCloseDate") && !effectiveTargetCloseDate.HasValue)
        {
            return Error.Validation(
                "CRM_STAGE_EXIT_FIELD_REQUIRED",
                "Target Close Date cannot be cleared after exiting a stage that requires it."
            );
        }

        opportunity.Title = effectiveTitle;
        opportunity.EstimatedAmount = effectiveEstimatedAmount;
        opportunity.CurrencyCode = effectiveCurrencyCode;
        opportunity.TargetCloseDate = effectiveTargetCloseDate;
        opportunity.DealKind = effectiveDealKind;
        opportunity.AccountId = newAccountId;
        opportunity.CanonicalContactId = newContactId;
        opportunity.AdvanceRowVersion();

        await EnsureOpportunityContactCorrelationIfMissingAsync(
            tenantId.Value,
            opportunity.Id,
            newContactId,
            ct
        );

        return await FinalizeUpdateResponseAsync(
            opportunity,
            opportunityId,
            tenantId.Value,
            callerUserId.Value,
            idempotencyKeyHash,
            payloadHash,
            ct
        );
    }
}
