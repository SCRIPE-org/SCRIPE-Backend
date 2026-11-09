using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Contacts;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Contacts;

/// <summary>
/// Handles <see cref="UpdateContactCommand"/> with optimistic concurrency and idempotency support.
/// </summary>
public sealed class UpdateContactCommandHandler
    : IRequestHandler<UpdateContactCommand, Result<CrmContactDto>>
{
    public const string OperationKey = "crm.contacts.update";

    private readonly ICrmContactPartyRefRepository _contactRepository;
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmPartyReadService _partyReadService;
    private readonly ICrmIdempotencyStore? _idempotencyStore;

    public UpdateContactCommandHandler(
        ICrmContactPartyRefRepository contactRepository,
        ICrmAccountPartyRefRepository accountRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmPartyReadService partyReadService,
        ICrmIdempotencyStore? idempotencyStore = null
    )
    {
        _contactRepository = contactRepository;
        _accountRepository = accountRepository;
        _unitOfWork = unitOfWork;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _partyReadService = partyReadService;
        _idempotencyStore = idempotencyStore;
    }

    public async Task<Result<CrmContactDto>> Handle(
        UpdateContactCommand request,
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

        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return Error.Validation(
                "CRM_CONTACT_INVALID_ID",
                "A valid contact identifier is required."
            );
        }

        string keyHash = string.Empty;
        string payloadHash = string.Empty;
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var trimmedKey = request.IdempotencyKey.Trim();
            if (trimmedKey.Length > 255)
            {
                return Error.Validation(
                    "CRM_VALIDATION_FAILED",
                    "IdempotencyKey cannot exceed 255 characters."
                );
            }

            keyHash = CrmIdempotencyHelper.ComputeSha256(trimmedKey);
            payloadHash = ComputePayloadHash(decryptedId.Value, request);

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
                    {
                        return CrmIdempotencyHelper.PayloadMismatchError();
                    }

                    return await RehydrateReplayResponseAsync(
                        existingReceipt,
                        decryptedId.Value,
                        ct
                    );
                }
            }
        }

        var contact = await _contactRepository.GetByIdWithTrackingAsync(decryptedId.Value, ct);
        if (contact == null || contact.TenantId != tenantId.Value || contact.IsDeleted)
        {
            return Error.NotFound(
                "CRM_CONTACT_NOT_FOUND",
                "The specified commercial contact does not exist."
            );
        }

        var activeGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            null,
            ct
        );

        if (
            !_visibilityPolicy.IsVisible(
                contact,
                tenantId.Value,
                callerUserId.Value,
                Array.Empty<Guid>(),
                activeGrants
            )
        )
        {
            return Error.Forbidden(
                "CRM_CONTACT_ACCESS_DENIED",
                "You do not have permission to modify this contact."
            );
        }

        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion) && contact.RowVersion != null)
        {
            var currentBase64 = Convert.ToBase64String(contact.RowVersion);
            if (!string.Equals(currentBase64, request.ExpectedRowVersion, StringComparison.Ordinal))
            {
                return Error.Conflict(
                    "CRM_CONCURRENCY_CONFLICT",
                    "The contact was modified by another operation. Please refresh and retry."
                );
            }
        }

        if (request.PrimaryAccountId != null)
        {
            if (string.IsNullOrWhiteSpace(request.PrimaryAccountId))
            {
                contact.PrimaryAccountId = null;
            }
            else
            {
                var decAcc = _idEncryption.TryDecrypt(request.PrimaryAccountId);
                if (decAcc.HasValue && decAcc.Value != Guid.Empty)
                {
                    var acc = await _accountRepository.GetByIdAsync(decAcc.Value, ct);
                    if (acc == null || acc.TenantId != tenantId.Value || acc.IsDeleted)
                    {
                        return Error.NotFound(
                            "CRM_ACCOUNT_NOT_FOUND",
                            "The specified primary account does not exist."
                        );
                    }
                    contact.PrimaryAccountId = decAcc.Value;
                }
            }
        }

        if (request.JobTitleSnapshot != null)
        {
            contact.JobTitleSnapshot = request.JobTitleSnapshot.Trim();
        }

        if (request.DepartmentName != null)
        {
            contact.DepartmentName = request.DepartmentName.Trim();
        }

        if (request.CommercialNotes != null)
        {
            contact.CommercialNotes = request.CommercialNotes.Trim();
        }

        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var decOwner = _idEncryption.TryDecrypt(request.OwnerUserId);
            if (decOwner.HasValue && decOwner.Value != Guid.Empty)
            {
                contact.OwnerUserId = decOwner.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            var decTeam = _idEncryption.TryDecrypt(request.OwnerTeamId);
            if (decTeam.HasValue && decTeam.Value != Guid.Empty)
            {
                contact.OwnerTeamId = decTeam.Value;
            }
        }

        contact.AdvanceRowVersion();
        contact.ModifiedAt = DateTime.UtcNow;
        contact.ModifiedBy = callerUserId.Value;

        _contactRepository.Update(contact);

        var responseDto = await BuildContactDtoAsync(contact, ct);

        if (!string.IsNullOrEmpty(keyHash) && _idempotencyStore is not null)
        {
            var receipt = new CrmIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                OperationKey = OperationKey,
                IdempotencyKeyHash = keyHash,
                PayloadHash = payloadHash,
                TargetEntityId = contact.Id,
                StatusCode = 200,
                ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(responseDto),
                ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
                ReplayCount = 0,
            };
            _idempotencyStore.AddReceipt(receipt);
        }

        var raceOutcome = await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
            _unitOfWork,
            _idempotencyStore,
            tenantId.Value,
            OperationKey,
            keyHash,
            payloadHash,
            winningReceipt => RehydrateReplayResponseAsync(winningReceipt, decryptedId.Value, ct),
            ct
        );

        if (raceOutcome.HasValue)
        {
            return raceOutcome.Value;
        }

        return responseDto;
    }

    private async Task<CrmContactDto> BuildContactDtoAsync(
        CrmContactPartyRef contact,
        CancellationToken ct
    )
    {
        CrmPartyMaskedSummaryDto? personSummary = null;
        CrmPartyMaskedSummaryDto? accountSummary = null;
        string? email = null;
        string? phone = null;
        try
        {
            personSummary = await _partyReadService.GetPartySummaryAsync(contact.PersonPartyId, ct);
            var contactPoints = await _partyReadService.GetPartyContactPointsAsync(
                contact.PersonPartyId,
                ct
            );
            email = contactPoints
                .FirstOrDefault(cp => cp.Kind.Equals("Email", StringComparison.OrdinalIgnoreCase))
                ?.Value;
            phone = contactPoints
                .FirstOrDefault(cp => cp.Kind.Equals("Phone", StringComparison.OrdinalIgnoreCase))
                ?.Value;

            if (contact.PrimaryAccountId.HasValue)
            {
                var acc = await _accountRepository.GetByIdAsync(contact.PrimaryAccountId.Value, ct);
                if (acc != null)
                {
                    accountSummary = await _partyReadService.GetPartySummaryAsync(acc.PartyId, ct);
                }
            }
        }
        catch
        {
            // Graceful fallback
        }

        return CrmContactDtoMapper.MapToDto(
            contact,
            _idEncryption,
            personSummary,
            accountSummary,
            email,
            phone
        );
    }

    private async Task<Result<CrmContactDto>> RehydrateReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        Guid fallbackContactId,
        CancellationToken ct
    )
    {
        if (_idempotencyStore is not null)
        {
            await _idempotencyStore.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
        }

        var cachedDto = CrmIdempotencyHelper.TryDeserializeSnapshot<CrmContactDto>(
            receipt.ResponsePayloadJson
        );
        if (cachedDto is not null)
        {
            return Result.Replay(cachedDto);
        }

        var targetId = receipt.TargetEntityId ?? fallbackContactId;
        var existingContact = await _contactRepository.GetByIdWithTrackingAsync(targetId, ct);
        if (existingContact is not null)
        {
            return Result.Replay(await BuildContactDtoAsync(existingContact, ct));
        }

        return Error.NotFound(
            "CRM_CONTACT_NOT_FOUND",
            "The specified commercial contact does not exist."
        );
    }

    private static string ComputePayloadHash(Guid contactId, UpdateContactCommand request)
    {
        var raw = string.Join(
            "|",
            contactId.ToString("N"),
            request.PrimaryAccountId?.Trim() ?? string.Empty,
            request.JobTitleSnapshot?.Trim() ?? string.Empty,
            request.DepartmentName?.Trim() ?? string.Empty,
            request.CommercialNotes?.Trim() ?? string.Empty,
            request.OwnerUserId?.Trim() ?? string.Empty,
            request.OwnerTeamId?.Trim() ?? string.Empty
        );

        return CrmIdempotencyHelper.ComputeSha256(raw);
    }
}
