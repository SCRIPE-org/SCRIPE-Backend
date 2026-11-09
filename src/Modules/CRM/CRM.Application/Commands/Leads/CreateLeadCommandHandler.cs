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
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Handles creation of CRM leads with D4 ownership, tenant scoping, FLS projection, and atomic idempotency guarantees.
/// </summary>
public sealed class CreateLeadCommandHandler
    : IRequestHandler<CreateLeadCommand, Result<CrmLeadDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public CreateLeadCommandHandler(
        ICrmLeadRepository leadRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver
    )
    {
        _leadRepository = leadRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<CrmLeadDto>> Handle(CreateLeadCommand request, CancellationToken ct)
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

        // Validate Idempotency Key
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

        var idempotencyKeyHash = ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        // Check for existing idempotency receipt
        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            "crm.leads.create",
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
                tenantId.Value,
                callerUserId.Value,
                ct
            );
        }

        // Determine owner
        var ownerUserId = callerUserId.Value;
        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var decryptedOwner = _idEncryption.TryDecrypt(request.OwnerUserId);
            if (decryptedOwner.HasValue && decryptedOwner.Value != Guid.Empty)
            {
                ownerUserId = decryptedOwner.Value;
            }
        }

        Guid? ownerTeamId = request.AssignedTeamId;
        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            var decryptedTeam = _idEncryption.TryDecrypt(request.OwnerTeamId);
            if (decryptedTeam.HasValue && decryptedTeam.Value != Guid.Empty)
            {
                ownerTeamId = decryptedTeam.Value;
            }
        }

        var title =
            !string.IsNullOrWhiteSpace(request.Title) ? request.Title.Trim()
            : !string.IsNullOrWhiteSpace(request.SubmissionContactName)
                ? request.SubmissionContactName.Trim()
            : !string.IsNullOrWhiteSpace(request.SubmissionCompanyName)
                ? request.SubmissionCompanyName.Trim()
            : !string.IsNullOrWhiteSpace(request.CompanyName) ? request.CompanyName.Trim()
            : "Untitled Lead";

        var companyName = request.CompanyName?.Trim() ?? request.SubmissionCompanyName?.Trim();
        var submissionCompanyName =
            request.SubmissionCompanyName?.Trim() ?? request.CompanyName?.Trim();
        var firstName = request.FirstName?.Trim();
        var lastName = request.LastName?.Trim();
        var submissionContactName =
            request.SubmissionContactName?.Trim()
            ?? (!string.IsNullOrWhiteSpace(firstName) ? $"{firstName} {lastName}".Trim() : null);

        var email =
            request.Email?.Trim().ToLowerInvariant()
            ?? request.SubmissionEmail?.Trim().ToLowerInvariant();
        var submissionEmail =
            request.SubmissionEmail?.Trim().ToLowerInvariant()
            ?? request.Email?.Trim().ToLowerInvariant();
        var phone = request.Phone?.Trim() ?? request.SubmissionPhone?.Trim();
        var submissionPhone = request.SubmissionPhone?.Trim() ?? request.Phone?.Trim();

        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OwnerUserId = ownerUserId,
            OwnerTeamId = ownerTeamId,
            Title = title,
            FirstName = firstName,
            LastName = lastName,
            CompanyName = companyName,
            Email = email,
            Phone = phone,
            Source = request.Source?.Trim() ?? request.SourceCode?.Trim(),
            EstimatedValue = request.EstimatedValue,
            Currency = string.IsNullOrWhiteSpace(request.Currency)
                ? "SAR"
                : request.Currency.Trim().ToUpperInvariant(),
            Notes = request.Notes?.Trim(),
            Status = LeadStatus.New,
            SubmissionCompanyName = submissionCompanyName,
            SubmissionContactName = submissionContactName,
            SubmissionEmail = submissionEmail,
            SubmissionPhone = submissionPhone,
            SubmissionMessage = request.SubmissionMessage?.Trim(),
            SourceCode = request.SourceCode?.Trim() ?? request.Source?.Trim(),
            SourceReference = request.SourceReference?.Trim(),
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        // Stage both lead and receipt in a single transaction
        await _leadRepository.AddAsync(lead, ct);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        var dto = CrmLeadDtoMapper.MapToDto(lead, restrictedFields, _idEncryption, isReplay: false);

        var receipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OperationKey = "crm.leads.create",
            IdempotencyKeyHash = idempotencyKeyHash,
            PayloadHash = payloadHash,
            TargetEntityId = lead.Id,
            StatusCode = 201,
            ResponsePayloadJson = CRM.Application.Common.CrmIdempotencyHelper.SerializeSnapshot(
                dto
            ),
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
        };

        _idempotencyStore.AddReceipt(receipt);

        var (savedPrimary, winningReceipt, raceError) =
            await CRM.Application.Common.CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
                _unitOfWork,
                _idempotencyStore,
                tenantId.Value,
                "crm.leads.create",
                idempotencyKeyHash,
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

    private async Task<Result<CrmLeadDto>> BuildReplayResponseAsync(
        CrmIdempotencyReceipt existingReceipt,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (!existingReceipt.TargetEntityId.HasValue)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var existingLead = await _leadRepository.GetByIdAsync(
            existingReceipt.TargetEntityId.Value,
            ct
        );
        if (existingLead == null || existingLead.IsDeleted)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var callerTeamIds = Array.Empty<Guid>();
        var canView = await _visibilityPolicy.CanViewRecordAsync(
            existingLead,
            tenantId,
            callerUserId,
            callerTeamIds,
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct
        );

        if (!canView)
        {
            // Never leak existence of records caller cannot view
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);

        var replayRestrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        return CrmLeadDtoMapper.MapToDto(
            existingLead,
            replayRestrictedFields,
            _idEncryption,
            isReplay: true
        );
    }

    private static string ComputePayloadHash(CreateLeadCommand request)
    {
        var canonical = new
        {
            Title = request.Title?.Trim(),
            FirstName = request.FirstName?.Trim(),
            LastName = request.LastName?.Trim(),
            SubmissionCompanyName = request.SubmissionCompanyName?.Trim(),
            SubmissionContactName = request.SubmissionContactName?.Trim(),
            CompanyName = request.CompanyName?.Trim(),
            Email = request.Email?.Trim().ToLowerInvariant(),
            SubmissionEmail = request.SubmissionEmail?.Trim().ToLowerInvariant(),
            Phone = request.Phone?.Trim(),
            SubmissionPhone = request.SubmissionPhone?.Trim(),
            SubmissionMessage = request.SubmissionMessage?.Trim(),
            Source = request.Source?.Trim(),
            SourceCode = request.SourceCode?.Trim(),
            SourceReference = request.SourceReference?.Trim(),
            request.EstimatedValue,
            Currency = request.Currency?.Trim().ToUpperInvariant(),
            Notes = request.Notes?.Trim(),
            request.AssignedTeamId,
            request.OwnerUserId,
            request.OwnerTeamId,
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
