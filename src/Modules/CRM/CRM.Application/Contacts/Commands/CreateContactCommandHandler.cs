using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Contacts.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Contacts.Commands;

public sealed class CreateContactCommandHandler : IRequestHandler<CreateContactCommand, Result<CrmContactDto>>
{
    private readonly ICrmContactPartyRefRepository _contactRepository;
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmPartyReadService _partyReadService;

    public CreateContactCommandHandler(
        ICrmContactPartyRefRepository contactRepository,
        ICrmAccountPartyRefRepository accountRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmPartyReadService partyReadService)
    {
        _contactRepository = contactRepository;
        _accountRepository = accountRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _partyReadService = partyReadService;
    }

    public async Task<Result<CrmContactDto>> Handle(CreateContactCommand request, CancellationToken ct)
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

        var decryptedPersonId = _idEncryption.TryDecrypt(request.PersonPartyId);
        if (!decryptedPersonId.HasValue && Guid.TryParse(request.PersonPartyId, out var parsedPersonId))
        {
            decryptedPersonId = parsedPersonId;
        }

        if (!decryptedPersonId.HasValue || decryptedPersonId.Value == Guid.Empty)
        {
            return Error.Validation("CRM_CONTACT_INVALID_PARTY", "A valid PartyKernel person ID is required.");
        }

        Guid? primaryAccountId = null;
        if (!string.IsNullOrWhiteSpace(request.PrimaryAccountId))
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
                primaryAccountId = decAcc.Value;
            }
        }

        var existing = await _contactRepository.GetByPersonPartyIdAsync(decryptedPersonId.Value, ct);
        if (existing != null && existing.TenantId == tenantId.Value && !existing.IsDeleted)
        {
            return Error.Conflict("CRM_CONTACT_ALREADY_EXISTS", "A commercial contact already exists for this person party.");
        }

        var ownerUserId = callerUserId.Value;
        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var decOwner = _idEncryption.TryDecrypt(request.OwnerUserId);
            if (!decOwner.HasValue && Guid.TryParse(request.OwnerUserId, out var pOwner))
            {
                decOwner = pOwner;
            }
            if (decOwner.HasValue && decOwner.Value != Guid.Empty)
            {
                ownerUserId = decOwner.Value;
            }
        }

        Guid? ownerTeamId = null;
        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            var decTeam = _idEncryption.TryDecrypt(request.OwnerTeamId);
            if (!decTeam.HasValue && Guid.TryParse(request.OwnerTeamId, out var pTeam))
            {
                decTeam = pTeam;
            }
            if (decTeam.HasValue && decTeam.Value != Guid.Empty)
            {
                ownerTeamId = decTeam.Value;
            }
        }

        var contact = new CrmContactPartyRef
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            PersonPartyId = decryptedPersonId.Value,
            PrimaryAccountId = primaryAccountId,
            JobTitleSnapshot = request.JobTitleSnapshot?.Trim(),
            DepartmentName = request.DepartmentName?.Trim(),
            CommercialNotes = request.CommercialNotes?.Trim(),
            OwnerUserId = ownerUserId,
            OwnerTeamId = ownerTeamId,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = callerUserId.Value
        };

        await _contactRepository.AddAsync(contact, ct);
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
