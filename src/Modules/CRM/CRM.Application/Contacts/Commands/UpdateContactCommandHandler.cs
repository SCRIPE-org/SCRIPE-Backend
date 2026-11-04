using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Contacts.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Contacts.Commands;

public sealed class UpdateContactCommandHandler : IRequestHandler<UpdateContactCommand, Result<CrmContactDto>>
{
    private readonly ICrmContactPartyRefRepository _contactRepository;
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmPartyReadService _partyReadService;

    public UpdateContactCommandHandler(
        ICrmContactPartyRefRepository contactRepository,
        ICrmAccountPartyRefRepository accountRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmPartyReadService partyReadService)
    {
        _contactRepository = contactRepository;
        _accountRepository = accountRepository;
        _unitOfWork = unitOfWork;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _partyReadService = partyReadService;
    }

    public async Task<Result<CrmContactDto>> Handle(UpdateContactCommand request, CancellationToken ct)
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

        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (!decryptedId.HasValue && Guid.TryParse(request.Id, out var parsedId))
        {
            decryptedId = parsedId;
        }

        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return Error.Validation("CRM_CONTACT_INVALID_ID", "A valid contact identifier is required.");
        }

        var contact = await _contactRepository.GetByIdWithTrackingAsync(decryptedId.Value, ct);
        if (contact == null || contact.TenantId != tenantId.Value || contact.IsDeleted)
        {
            return Error.NotFound("CRM_CONTACT_NOT_FOUND", "The specified commercial contact does not exist.");
        }

        var activeGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            null,
            ct);

        if (!_visibilityPolicy.IsVisible(contact, tenantId.Value, callerUserId.Value, Array.Empty<Guid>(), activeGrants))
        {
            return Error.Forbidden("CRM_CONTACT_ACCESS_DENIED", "You do not have permission to modify this contact.");
        }

        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion) && contact.RowVersion != null)
        {
            var currentBase64 = Convert.ToBase64String(contact.RowVersion);
            if (!string.Equals(currentBase64, request.ExpectedRowVersion, StringComparison.Ordinal))
            {
                return Error.Conflict("CRM_CONCURRENCY_CONFLICT", "The contact was modified by another operation. Please refresh and retry.");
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
                if (!decAcc.HasValue && Guid.TryParse(request.PrimaryAccountId, out var pAcc))
                {
                    decAcc = pAcc;
                }
                if (decAcc.HasValue && decAcc.Value != Guid.Empty)
                {
                    var acc = await _accountRepository.GetByIdAsync(decAcc.Value, ct);
                    if (acc == null || acc.TenantId != tenantId.Value || acc.IsDeleted)
                    {
                        return Error.NotFound("CRM_ACCOUNT_NOT_FOUND", "The specified primary account does not exist.");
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
            if (!decOwner.HasValue && Guid.TryParse(request.OwnerUserId, out var pOwner))
            {
                decOwner = pOwner;
            }
            if (decOwner.HasValue && decOwner.Value != Guid.Empty)
            {
                contact.OwnerUserId = decOwner.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            var decTeam = _idEncryption.TryDecrypt(request.OwnerTeamId);
            if (!decTeam.HasValue && Guid.TryParse(request.OwnerTeamId, out var pTeam))
            {
                decTeam = pTeam;
            }
            if (decTeam.HasValue && decTeam.Value != Guid.Empty)
            {
                contact.OwnerTeamId = decTeam.Value;
            }
        }

        contact.AdvanceRowVersion();
        contact.ModifiedAt = DateTime.UtcNow;
        contact.ModifiedBy = callerUserId.Value;

        _contactRepository.Update(contact);
        await _unitOfWork.SaveChangesAsync(ct);

        CrmPartyMaskedSummaryDto? personSummary = null;
        CrmPartyMaskedSummaryDto? accountSummary = null;
        string? email = null;
        string? phone = null;
        try
        {
            personSummary = await _partyReadService.GetPartySummaryAsync(contact.PersonPartyId, ct);
            var contactPoints = await _partyReadService.GetPartyContactPointsAsync(contact.PersonPartyId, ct);
            email = contactPoints.FirstOrDefault(cp => cp.Kind.Equals("Email", StringComparison.OrdinalIgnoreCase))?.Value;
            phone = contactPoints.FirstOrDefault(cp => cp.Kind.Equals("Phone", StringComparison.OrdinalIgnoreCase))?.Value;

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

        return CrmContactDtoMapper.MapToDto(contact, _idEncryption, personSummary, accountSummary, email, phone);
    }
}
