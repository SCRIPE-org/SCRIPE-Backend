using CRM.Application.DTOs.Opportunities;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Handler for <see cref="AddDealContactRoleCommand"/> enforcing tenant and D4/B record visibility on the parent opportunity.
/// </summary>
public sealed class AddDealContactRoleCommandHandler
    : IRequestHandler<AddDealContactRoleCommand, Result<CrmDealContactRoleDto>>
{
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public AddDealContactRoleCommandHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _opportunityRepository = opportunityRepository;
        _visibilityPolicy = visibilityPolicy;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<CrmDealContactRoleDto>> Handle(
        AddDealContactRoleCommand request,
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

        if (!TryResolveGuid(request.OpportunityId, out var oppId))
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var opportunity = await _opportunityRepository.GetByIdWithTrackingAsync(oppId, ct);
        if (opportunity is null || opportunity.IsDeleted || opportunity.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        if (
            _currentUser.Id.HasValue
            && _currentUser.Id.Value != Guid.Empty
            && !_currentUser.IsSystemProtectedAdmin
        )
        {
            var canView = await _visibilityPolicy.CanViewRecordAsync(
                opportunity,
                tenantId.Value,
                _currentUser.Id.Value,
                request.CallerTeamIds ?? Array.Empty<Guid>(),
                DateTime.UtcNow,
                CrmGrantEntityType.Opportunity,
                ct
            );
            if (!canView)
            {
                return Error.NotFound("NotFound", "Opportunity was not found.");
            }
        }

        Guid contactPartyGuid;
        if (
            !string.IsNullOrWhiteSpace(request.ContactPartyId)
            && TryResolveGuid(request.ContactPartyId, out var parsedParty)
        )
        {
            contactPartyGuid = parsedParty;
        }
        else
        {
            contactPartyGuid = opportunity.PartyId ?? Guid.NewGuid();
        }

        var roleEntity = new CrmDealContactRole
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OpportunityId = oppId,
            ContactPartyId = contactPartyGuid,
            StakeholderRole = request.StakeholderRole.Trim(),
            IsPrimary = request.IsPrimary,
            Notes = request.Notes?.Trim(),
        };

        if (request.IsPrimary || string.IsNullOrWhiteSpace(opportunity.PrimaryContactRole))
        {
            opportunity.PrimaryContactRole = roleEntity.StakeholderRole;
            opportunity.AdvanceRowVersion();
        }

        await _opportunityRepository.AddContactRoleAsync(roleEntity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<CrmDealContactRoleDto>.Success(
            new CrmDealContactRoleDto(
                Id: _idEncryption.Encrypt(roleEntity.Id),
                OpportunityId: _idEncryption.Encrypt(roleEntity.OpportunityId),
                ContactPartyId: _idEncryption.Encrypt(roleEntity.ContactPartyId),
                StakeholderRole: roleEntity.StakeholderRole,
                IsPrimary: roleEntity.IsPrimary,
                Notes: roleEntity.Notes,
                CreatedAt: roleEntity.CreatedAt
            )
        );
    }

    private bool TryResolveGuid(string encryptedOrRaw, out Guid guid)
    {
        var dec = _idEncryption.TryDecrypt(encryptedOrRaw);
        if (dec.HasValue && dec.Value != Guid.Empty)
        {
            guid = dec.Value;
            return true;
        }
        return Guid.TryParse(encryptedOrRaw, out guid);
    }
}
