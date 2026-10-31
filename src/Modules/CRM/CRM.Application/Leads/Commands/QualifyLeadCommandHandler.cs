using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Leads.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Leads.Commands;

public sealed class QualifyLeadCommandHandler : IRequestHandler<QualifyLeadCommand, Result<CrmLeadDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public QualifyLeadCommandHandler(
        ICrmLeadRepository leadRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver)
    {
        _leadRepository = leadRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<CrmLeadDto>> Handle(QualifyLeadCommand request, CancellationToken ct)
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
        var idempotencyKeyHash = ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        // Check for existing idempotency receipt
        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            "crm.leads.qualify",
            idempotencyKeyHash,
            ct);

        if (existingReceipt != null)
        {
            if (!string.Equals(existingReceipt.PayloadHash, payloadHash, StringComparison.OrdinalIgnoreCase))
            {
                return Error.Conflict("CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH", "An idempotency key collision with mismatched payload was detected.");
            }

            var cachedLead = await _leadRepository.GetByIdAsync(leadId, ct);
            if (cachedLead == null || cachedLead.IsDeleted || cachedLead.TenantId != tenantId.Value)
            {
                return Error.NotFound("NotFound", "Lead was not found.");
            }

            var canViewCached = await _visibilityPolicy.CanViewRecordAsync(
                cachedLead,
                tenantId.Value,
                callerUserId.Value,
                Array.Empty<Guid>(),
                DateTime.UtcNow,
                CrmGrantEntityType.Lead,
                ct);

            if (!canViewCached)
            {
                return Error.NotFound("NotFound", "Lead was not found.");
            }

            await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);
            var replayRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.leads", ct);
            return CrmLeadDtoMapper.MapToDto(cachedLead, replayRestricted, _idEncryption, isReplay: true);
        }

        var lead = await _leadRepository.GetByIdWithTrackingAsync(leadId, ct);
        if (lead == null || lead.IsDeleted || lead.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var canView = await _visibilityPolicy.CanViewRecordAsync(
            lead,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct);

        if (!canView)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        if (lead.IsTerminal)
        {
            return Error.Conflict("CRM_LEAD_ALREADY_TERMINAL", $"Cannot change state of lead in terminal state {lead.Status}.");
        }

        // Optimistic concurrency check
        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion) && lead.RowVersion != null)
        {
            try
            {
                var expectedBytes = Convert.FromBase64String(request.ExpectedRowVersion);
                if (!expectedBytes.AsSpan().SequenceEqual(lead.RowVersion))
                {
                    return Error.Conflict("CRM_CONCURRENCY_CONFLICT", "The record was modified by another user. Reload and review changes.");
                }
            }
            catch (FormatException)
            {
                return Error.Conflict("CRM_CONCURRENCY_CONFLICT", "Invalid expected row version token.");
            }
        }

        if (request.Decision == QualificationDecision.Disqualified)
        {
            if (string.IsNullOrWhiteSpace(request.DisqualificationReasonCode))
            {
                return Error.Validation("CRM_VALIDATION_FAILED", "Disqualification reason code is required when disqualifying a lead.");
            }

            lead.Disqualify(
                request.DisqualificationReason ?? request.DisqualificationReasonCode,
                request.DisqualificationReasonCode.Trim());
            lead.QualificationNotes = request.QualificationNotes?.Trim() ?? lead.QualificationNotes;
        }
        else
        {
            lead.Qualify(callerUserId.Value, request.QualificationNotes?.Trim());
        }

        var receipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OperationKey = "crm.leads.qualify",
            IdempotencyKeyHash = idempotencyKeyHash,
            PayloadHash = payloadHash,
            TargetEntityId = lead.Id,
            StatusCode = 200,
            ResponsePayloadJson = string.Empty,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
        };

        _idempotencyStore.AddReceipt(receipt);

        await _unitOfWork.SaveChangesAsync(ct);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.leads", ct);
        return CrmLeadDtoMapper.MapToDto(lead, restrictedFields, _idEncryption, isReplay: false);
    }

    private static string ComputePayloadHash(QualifyLeadCommand request)
    {
        var canonical = new
        {
            request.LeadId,
            Decision = request.Decision.ToString(),
            DisqualificationReasonCode = request.DisqualificationReasonCode?.Trim(),
            DisqualificationReason = request.DisqualificationReason?.Trim(),
            QualificationNotes = request.QualificationNotes?.Trim()
        };
        var json = JsonSerializer.Serialize(canonical);
        return ComputeSha256(json);
    }

    private static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
