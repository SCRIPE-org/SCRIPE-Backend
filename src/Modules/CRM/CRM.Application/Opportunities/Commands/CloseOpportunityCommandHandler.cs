using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Opportunities.Commands;

public sealed class CloseOpportunityCommandHandler : IRequestHandler<CloseOpportunityCommand, Result<CrmOpportunityDto>>
{
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ITenantProvisioner? _tenantProvisioner;
    private readonly ICrmSalesActivityRepository? _activityRepository;

    public CloseOpportunityCommandHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ITenantProvisioner? tenantProvisioner = null,
        ICrmSalesActivityRepository? activityRepository = null)
    {
        _opportunityRepository = opportunityRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _tenantProvisioner = tenantProvisioner;
        _activityRepository = activityRepository;
    }

    public async Task<Result<CrmOpportunityDto>> Handle(CloseOpportunityCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        }

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized("NotAuthenticated", "An authenticated user context is required.");
        }

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.opportunities.close"))
        {
            return Error.Forbidden("CRM_FORBIDDEN", "Missing required permission: crm.opportunities.close.");
        }

        var isPlatformOrHq = _currentUser.IsSystemProtectedAdmin ||
                             _currentUser.HasPermission("provider.sales.fulfillment.request") ||
                             !_currentUser.ClaimTenantId.HasValue;

        if (!isPlatformOrHq)
        {
            if (request.HqOutcomeKind.HasValue || !string.IsNullOrWhiteSpace(request.ApprovalEvidenceRef))
            {
                return Error.Validation("CRM_VALIDATION_FAILED", "HQ outcome kind and approval evidence reference are only valid for SCRIPE HQ tenant.");
            }
        }

        if (request.HqOutcomeKind == HqOutcomeKind.ExistingTenantExpansion && string.IsNullOrWhiteSpace(request.TargetExistingTenantId))
        {
            return Error.Validation("CRM_VALIDATION_FAILED", "Target existing tenant ID is required when HQ outcome kind is ExistingTenantExpansion.");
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
        var idempotencyKeyHash = ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            "crm.opportunities.close",
            idempotencyKeyHash,
            ct);

        if (existingReceipt != null)
        {
            if (!string.Equals(existingReceipt.PayloadHash, payloadHash, StringComparison.OrdinalIgnoreCase))
            {
                return Error.Conflict("CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH", "An idempotency key collision with mismatched payload was detected.");
            }

            var cached = await _opportunityRepository.GetByIdAsync(opportunityId, ct);
            if (cached == null || cached.IsDeleted || cached.TenantId != tenantId.Value)
            {
                return Error.NotFound("NotFound", "Opportunity was not found.");
            }

            var canViewCached = await _visibilityPolicy.CanViewRecordAsync(
                cached,
                tenantId.Value,
                callerUserId.Value,
                Array.Empty<Guid>(),
                DateTime.UtcNow,
                CrmGrantEntityType.Opportunity,
                ct);

            if (!canViewCached)
            {
                return Error.NotFound("NotFound", "Opportunity was not found.");
            }

            await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);
            var replayRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.opportunities", ct);
            return CrmOpportunityDtoMapper.MapToDto(cached, replayRestricted, _idEncryption, isReplay: true);
        }

        var opportunity = await _opportunityRepository.GetByIdWithTrackingAsync(opportunityId, ct);
        if (opportunity == null || opportunity.IsDeleted || opportunity.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var canView = await _visibilityPolicy.CanViewRecordAsync(
            opportunity,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Opportunity,
            ct);

        if (!canView)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion))
        {
            var expectedVersion = request.ExpectedRowVersion.Trim();
            var currentVersion = opportunity.RowVersion != null ? Convert.ToBase64String(opportunity.RowVersion) : string.Empty;
            if (!string.Equals(expectedVersion, currentVersion, StringComparison.Ordinal))
            {
                return Error.Conflict("CRM_CONCURRENCY_CONFLICT", "The opportunity was modified by another operation.");
            }
        }

        if (opportunity.IsClosed)
        {
            return Error.Validation("CRM_OPPORTUNITY_ALREADY_CLOSED", "Opportunity is already closed.");
        }

        var closedAtUtc = DateTime.UtcNow;
        string toStageKey;
        string toStageLabelEn;
        string toStageLabelAr;
        OpportunityStatus toStatus;
        OpportunityStageTransitionKind transitionKind;

        if (request.Outcome == OpportunityStatus.Won)
        {
            // PD-1 Non-Bypassable Party Gate:
            if (!opportunity.PartyId.HasValue)
            {
                return Error.Validation("CRM_OPPORTUNITY_PARTY_REQUIRED", "A verified canonical Party must be linked before advancing to Proposal, closing Won, or requesting fulfillment.");
            }

            if (string.IsNullOrWhiteSpace(request.CloseNotes))
            {
                return Error.Validation("CRM_VALIDATION_FAILED", "Close notes are required when closing an opportunity as Won.");
            }

            Guid? targetExistingTenantId = null;
            if (!string.IsNullOrWhiteSpace(request.TargetExistingTenantId))
            {
                var decryptedTenant = _idEncryption.TryDecrypt(request.TargetExistingTenantId);
                if (decryptedTenant.HasValue && decryptedTenant.Value != Guid.Empty)
                {
                    targetExistingTenantId = decryptedTenant.Value;
                }
            }

            var closeNotes = request.CloseNotes.Trim();

            // HQ New SaaS fulfillment: if provisioning details are supplied and caller is platform/HQ, trigger tenant creation
            if (isPlatformOrHq &&
                request.HqOutcomeKind == HqOutcomeKind.NewSaaS &&
                !string.IsNullOrWhiteSpace(request.ProvisioningEditionId) &&
                _tenantProvisioner != null)
            {
                var tenantName = !string.IsNullOrWhiteSpace(request.ProvisioningTenantName)
                    ? request.ProvisioningTenantName.Trim()
                    : opportunity.Title;
                var adminEmail = !string.IsNullOrWhiteSpace(request.ProvisioningAdminEmail)
                    ? request.ProvisioningAdminEmail.Trim()
                    : $"admin@{NormalizeSubdomain(tenantName).ToLowerInvariant()}.example";

                TenantProvisionResult provisionResult;
                try
                {
                    provisionResult = await _tenantProvisioner.ProvisionAsync(
                        name: tenantName,
                        code: request.ProvisioningTenantCode,
                        adminEmail: adminEmail,
                        encryptedEditionId: request.ProvisioningEditionId,
                        subscriptionType: request.ProvisioningSubscriptionType,
                        currency: opportunity.CurrencyCode,
                        description: $"Provisioned from CRM Opportunity — {opportunity.Title}",
                        negotiatedAmount: opportunity.EstimatedAmount,
                        negotiatedCurrency: opportunity.CurrencyCode,
                        ct: ct,
                        skipPayment: true);
                }
                catch (Exception ex)
                {
                    return Error.Problem("CRM_PROVISIONING_FAILED", $"Tenant creation failed: {ex.Message}");
                }

                var decryptedProvisionedTenantId = _idEncryption.TryDecrypt(provisionResult.TenantId);
                if (decryptedProvisionedTenantId.HasValue && decryptedProvisionedTenantId.Value != Guid.Empty)
                {
                    targetExistingTenantId = decryptedProvisionedTenantId.Value;
                }

                closeNotes = $"{closeNotes}\n[Tenant Provisioned: {provisionResult.TenantId} (Admin: {provisionResult.AdminEmail}, Setup URL: {provisionResult.AccountSetupUrl})]";

                if (_activityRepository != null)
                {
                    var provActivity = new CrmSalesActivity
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId.Value,
                        OpportunityId = opportunity.Id,
                        ActivityKind = SalesActivityKind.ClosedWon,
                        Summary = $"New SaaS Tenant provisioned: {tenantName} ({provisionResult.TenantId})",
                        BodyText = $"Admin: {provisionResult.AdminEmail}\nSetup URL: {provisionResult.AccountSetupUrl}",
                        ActorDisplaySnapshot = _currentUser.Username ?? "Platform Sales Admin",
                        OccurredAtUtc = DateTime.UtcNow
                    };
                    await _activityRepository.AddAsync(provActivity, ct);
                }
            }

            toStageKey = "default.closed_won";
            toStageLabelEn = "Closed Won";
            toStageLabelAr = "مغلقة — رابحة";
            toStatus = OpportunityStatus.Won;
            transitionKind = OpportunityStageTransitionKind.ClosedWon;

            opportunity.CloseWon(
                closeNotes,
                closedAtUtc,
                callerUserId.Value,
                request.DealKind,
                request.HqOutcomeKind,
                targetExistingTenantId,
                request.ApprovalEvidenceRef?.Trim());
        }
        else
        {
            // Lost outcome: PartyId is not required per PD-1
            if (string.IsNullOrWhiteSpace(request.LossReasonCode))
            {
                return Error.Validation("CRM_VALIDATION_FAILED", "Loss reason code is required when closing an opportunity as Lost.");
            }

            var lossCode = request.LossReasonCode.Trim();
            if (string.Equals(lossCode, "competitor", StringComparison.OrdinalIgnoreCase) &&
                string.IsNullOrWhiteSpace(request.CompetitorName))
            {
                return Error.Validation("CRM_VALIDATION_FAILED", "Competitor name is required when closing with loss reason 'competitor'.");
            }

            toStageKey = "default.closed_lost";
            toStageLabelEn = "Closed Lost";
            toStageLabelAr = "مغلقة — خاسرة";
            toStatus = OpportunityStatus.Lost;
            transitionKind = OpportunityStageTransitionKind.ClosedLost;

            opportunity.CloseLost(
                lossCode,
                request.CompetitorName?.Trim(),
                closedAtUtc,
                callerUserId.Value,
                request.CloseNotes?.Trim());
        }

        var history = new CrmOpportunityStageHistory
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OpportunityId = opportunity.Id,
            PipelineId = opportunity.PipelineId,
            PipelineVersion = 1,
            FromStageKey = opportunity.LastActiveStageKey ?? opportunity.StageKey,
            ToStageKey = toStageKey,
            FromStageLabelEnSnapshot = opportunity.StageLabelEnSnapshot,
            FromStageLabelArSnapshot = opportunity.StageLabelArSnapshot,
            ToStageLabelEnSnapshot = toStageLabelEn,
            ToStageLabelArSnapshot = toStageLabelAr,
            FromStatus = OpportunityStatus.Open,
            ToStatus = toStatus,
            TransitionKind = transitionKind,
            UsedStageOverride = false,
            ActorUserId = callerUserId.Value,
            OccurredAtUtc = closedAtUtc
        };

        _opportunityRepository.AddStageHistory(history);

        var receipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OperationKey = "crm.opportunities.close",
            IdempotencyKeyHash = idempotencyKeyHash,
            PayloadHash = payloadHash,
            TargetEntityId = opportunity.Id,
            StatusCode = 200,
            ResponsePayloadJson = string.Empty,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
        };

        _idempotencyStore.AddReceipt(receipt);

        await _unitOfWork.SaveChangesAsync(ct);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.opportunities", ct);
        return CrmOpportunityDtoMapper.MapToDto(opportunity, restrictedFields, _idEncryption, isReplay: false);
    }

    private static string ComputePayloadHash(CloseOpportunityCommand request)
    {
        var canonical = new
        {
            request.OpportunityId,
            Outcome = request.Outcome.ToString(),
            DealKind = request.DealKind.ToString(),
            HqOutcomeKind = request.HqOutcomeKind?.ToString(),
            request.TargetExistingTenantId,
            LossReasonCode = request.LossReasonCode?.Trim(),
            CompetitorName = request.CompetitorName?.Trim(),
            CloseNotes = request.CloseNotes?.Trim(),
            ApprovalEvidenceRef = request.ApprovalEvidenceRef?.Trim(),
            request.ProvisioningTenantName,
            request.ProvisioningTenantCode,
            request.ProvisioningAdminEmail,
            request.ProvisioningEditionId,
            request.ProvisioningSubscriptionType
        };
        var json = JsonSerializer.Serialize(canonical);
        return ComputeSha256(json);
    }

    private static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string NormalizeSubdomain(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "workspace";
        var text = value.Trim().ToLowerInvariant();
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\s+", "-");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"[^a-z0-9-]", "");
        text = text.Trim('-');
        return string.IsNullOrWhiteSpace(text) ? "workspace" : (text.Length > 63 ? text[..63] : text);
    }
}
