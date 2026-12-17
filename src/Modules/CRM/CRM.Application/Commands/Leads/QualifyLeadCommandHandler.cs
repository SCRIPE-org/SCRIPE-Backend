using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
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
/// Handles <see cref="QualifyLeadCommand"/> to qualify, disqualify, or revert a lead with idempotency support.
/// </summary>
public sealed partial class QualifyLeadCommandHandler
    : IRequestHandler<QualifyLeadCommand, Result<CrmLeadDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmOpportunityRepository? _opportunityRepository;
    private readonly ICrmPipelineRepository? _pipelineRepository;
    private readonly IWorkflowEngine _workflowEngine;
    private readonly ICrmSalesActivityRepository? _activityRepository;
    private readonly CrmStageGovernanceDependencies? _governanceDependencies;

    public QualifyLeadCommandHandler(
        ICrmLeadRepository leadRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmOpportunityRepository? opportunityRepository = null,
        ICrmPipelineRepository? pipelineRepository = null,
        IWorkflowEngine? workflowEngine = null,
        ICrmSalesActivityRepository? activityRepository = null,
        CrmStageGovernanceDependencies? governanceDependencies = null
    )
    {
        _leadRepository = leadRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _opportunityRepository = opportunityRepository;
        _pipelineRepository = pipelineRepository;
        _workflowEngine = workflowEngine ?? new UniversalWorkflowEngine();
        _activityRepository = activityRepository;
        _governanceDependencies = governanceDependencies;
    }

    public async Task<Result<CrmLeadDto>> Handle(QualifyLeadCommand request, CancellationToken ct)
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
            !_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.leads.qualify")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.leads.qualify."
            );
        }

        var decryptedLeadId = _idEncryption.TryDecrypt(request.LeadId);
        if (!decryptedLeadId.HasValue || decryptedLeadId.Value == Guid.Empty)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var leadId = decryptedLeadId.Value;

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return Error.Validation("CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency key is required.");
        }

        var idempotencyKey = request.IdempotencyKey.Trim();
        if (idempotencyKey.Length < 8 || idempotencyKey.Length > 128)
        {
            return Error.Validation(
                "CRM_IDEMPOTENCY_KEY_INVALID",
                "Idempotency key must be between 8 and 128 characters."
            );
        }

        var idempotencyKeyHash = CRM.Application.Common.CrmIdempotencyHelper.ComputeSha256(
            idempotencyKey
        );
        var payloadHash = ComputePayloadHash(request);

        // Check for existing idempotency receipt
        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            "crm.leads.qualify",
            idempotencyKeyHash,
            ct
        );

        if (existingReceipt != null)
        {
            if (
                !CRM.Application.Common.CrmIdempotencyHelper.HashesMatch(
                    existingReceipt.PayloadHash,
                    payloadHash
                )
            )
            {
                return Error.Conflict(
                    "CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH",
                    "An idempotency key collision with mismatched payload was detected."
                );
            }

            return await BuildReplayResponseAsync(
                existingReceipt,
                leadId,
                tenantId.Value,
                callerUserId.Value,
                ct
            );
        }

        var lead = await _leadRepository.GetByIdWithTrackingAsync(leadId, ct);
        if (lead == null || lead.IsDeleted || lead.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var canQualify = await _visibilityPolicy.CanPerformActionOnRecordAsync(
            lead,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            ["crm.leads.qualify"],
            CrmGrantEntityType.Lead,
            ct
        );

        if (!canQualify)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        // Optimistic concurrency check
        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion) && lead.RowVersion != null)
        {
            try
            {
                var expectedBytes = Convert.FromBase64String(request.ExpectedRowVersion);
                if (!expectedBytes.AsSpan().SequenceEqual(lead.RowVersion))
                {
                    return Error.Conflict(
                        "CRM_CONCURRENCY_CONFLICT",
                        "The record was modified by another user. Reload and review changes."
                    );
                }
            }
            catch (FormatException)
            {
                return Error.Conflict(
                    "CRM_CONCURRENCY_CONFLICT",
                    "Invalid expected row version token."
                );
            }
        }

        var workflowGateErr = await EvaluateQualifyWorkflowGateAsync(lead, request, ct);
        if (workflowGateErr is not null)
        {
            return workflowGateErr;
        }

        return await ExecuteQualifyWithQuotaAsync(
            lead,
            request,
            leadId,
            tenantId.Value,
            callerUserId.Value,
            idempotencyKeyHash,
            payloadHash,
            ct
        );
    }
}
