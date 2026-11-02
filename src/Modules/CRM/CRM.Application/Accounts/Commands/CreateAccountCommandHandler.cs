using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Accounts.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Accounts.Commands;

public sealed class CreateAccountCommandHandler : IRequestHandler<CreateAccountCommand, Result<CrmAccountDto>>
{
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmPartyReadService _partyReadService;

    public CreateAccountCommandHandler(
        ICrmAccountPartyRefRepository accountRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmPartyReadService partyReadService)
    {
        _accountRepository = accountRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _partyReadService = partyReadService;
    }

    public async Task<Result<CrmAccountDto>> Handle(CreateAccountCommand request, CancellationToken ct)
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

        var decryptedPartyId = _idEncryption.TryDecrypt(request.PartyId);
        if (!decryptedPartyId.HasValue && Guid.TryParse(request.PartyId, out var parsedPartyId))
        {
            decryptedPartyId = parsedPartyId;
        }

        if (!decryptedPartyId.HasValue || decryptedPartyId.Value == Guid.Empty)
        {
            return Error.Validation("CRM_ACCOUNT_INVALID_PARTY", "A valid PartyKernel organization ID is required.");
        }

        var existing = await _accountRepository.GetByPartyIdAsync(decryptedPartyId.Value, ct);
        if (existing != null && existing.TenantId == tenantId.Value && !existing.IsDeleted)
        {
            return Error.Conflict("CRM_ACCOUNT_ALREADY_EXISTS", "A commercial account already exists for this organization party.");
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

        var account = new CrmAccountPartyRef
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            PartyId = decryptedPartyId.Value,
            PartyTypeSnapshot = PartyTypeSnapshot.Organization,
            CommercialTierCode = string.IsNullOrWhiteSpace(request.CommercialTierCode) ? "Standard" : request.CommercialTierCode.Trim(),
            PreferredCurrencyCode = string.IsNullOrWhiteSpace(request.PreferredCurrencyCode) ? "SAR" : request.PreferredCurrencyCode.Trim().ToUpperInvariant(),
            CommercialNotes = request.CommercialNotes?.Trim(),
            OwnerUserId = ownerUserId,
            OwnerTeamId = ownerTeamId,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = callerUserId.Value
        };

        await _accountRepository.AddAsync(account, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        CrmPartyMaskedSummaryDto? partySummary = null;
        try
        {
            partySummary = await _partyReadService.GetPartySummaryAsync(account.PartyId, ct);
        }
        catch
        {
            // Graceful fallback
        }

        return CrmAccountDtoMapper.MapToDto(account, _idEncryption, partySummary, 0, 0);
    }
}
