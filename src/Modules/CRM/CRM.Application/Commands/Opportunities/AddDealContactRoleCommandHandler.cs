using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Opportunities;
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
    private readonly ICrmPersonContactRefRepository? _contactRepository;
    private readonly Core.Application.Abstractions.Crm.ICrmContactDirectoryReadService? _contactReadService;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public AddDealContactRoleCommandHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmPersonContactRefRepository? contactRepository = null,
        Core.Application.Abstractions.Crm.ICrmContactDirectoryReadService? contactReadService = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _opportunityRepository = opportunityRepository;
        _visibilityPolicy = visibilityPolicy;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _contactRepository = contactRepository;
        _contactReadService = contactReadService;
        _restrictedFieldsResolver = restrictedFieldsResolver;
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

        if (
            !_currentUser.IsSystemProtectedUser
            && !_currentUser.HasPermission("crm.opportunities.update")
            && !_currentUser.HasPermission("crm.opportunities.stage")
        )
        {
            return Error.Forbidden(
                "Forbidden",
                "You do not have permission to manage deal buying committee contacts."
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
            && !_currentUser.IsSystemProtectedUser
        )
        {
            var canModify = await _visibilityPolicy.CanPerformActionOnRecordAsync(
                opportunity,
                tenantId.Value,
                _currentUser.Id.Value,
                request.CallerTeamIds ?? Array.Empty<Guid>(),
                DateTime.UtcNow,
                ["crm.opportunities.update", "crm.opportunities.stage"],
                CrmGrantEntityType.Opportunity,
                ct
            );
            if (!canModify)
            {
                return Error.NotFound("NotFound", "Opportunity was not found.");
            }
        }

        if (opportunity.IsClosed)
        {
            return Error.Validation(
                "CRM_DEAL_CLOSED",
                "Cannot modify the buying committee on a closed opportunity."
            );
        }

        Guid contactContactGuid;
        if (string.IsNullOrWhiteSpace(request.CanonicalContactId))
        {
            return Error.Validation(
                "CRM_INVALID_CONTACT_ID",
                "A valid encrypted Contact ID is required."
            );
        }

        var decryptedContact = _idEncryption.TryDecrypt(request.CanonicalContactId.Trim());
        if (!decryptedContact.HasValue || decryptedContact.Value == Guid.Empty)
        {
            return Error.Validation(
                "CRM_INVALID_CONTACT_ID",
                "The specified Contact ID is invalid."
            );
        }

        var resolvedContact =
            await CRM.Application.Common.CrmReferenceValidationHelper.ResolveTenantContactOrContactAsync(
                tenantId.Value,
                decryptedContact.Value,
                _contactRepository,
                _contactReadService,
                ct
            );
        if (resolvedContact.IsFailure)
        {
            return resolvedContact.Error;
        }

        contactContactGuid = resolvedContact.Value.PersonContactId;

        var existingRole = await _opportunityRepository.FindContactRoleIncludingDeletedAsync(
            tenantId.Value,
            oppId,
            contactContactGuid,
            ct
        );

        CrmDealContactRole roleEntity;
        if (existingRole != null)
        {
            if (!existingRole.IsDeleted)
            {
                return Error.Conflict(
                    "CRM_DUPLICATE_DEAL_CONTACT",
                    "This contact is already assigned a role on this deal's buying committee."
                );
            }

            existingRole.IsDeleted = false;
            existingRole.DeletedAt = null;
            existingRole.DeletedBy = null;
            existingRole.StakeholderRole = request.StakeholderRole.Trim();
            existingRole.IsPrimary = request.IsPrimary;
            existingRole.Notes = request.Notes?.Trim();
            existingRole.ModifiedAt = DateTime.UtcNow;
            existingRole.ModifiedBy = _currentUser.Id;
            roleEntity = existingRole;
        }
        else
        {
            roleEntity = new CrmDealContactRole
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                OpportunityId = oppId,
                CanonicalContactId = contactContactGuid,
                StakeholderRole = request.StakeholderRole.Trim(),
                IsPrimary = request.IsPrimary,
                Notes = request.Notes?.Trim(),
            };
            await _opportunityRepository.AddContactRoleAsync(roleEntity, ct);
        }

        if (roleEntity.IsPrimary)
        {
            await _opportunityRepository.ClearPrimaryContactFlagAsync(oppId, roleEntity.Id, ct);
        }

        if (request.IsPrimary || string.IsNullOrWhiteSpace(opportunity.PrimaryContactRole))
        {
            opportunity.PrimaryContactRole = roleEntity.StakeholderRole;
            opportunity.AdvanceRowVersion();
        }

        await _unitOfWork.SaveChangesAsync(ct);

        string? contactDisplayName = null;
        string? email = null;
        string? jobTitle = null;
        var restrictedContactFields =
            _restrictedFieldsResolver != null
                ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.contacts", ct)
                    ?? new HashSet<string>()
                : new HashSet<string>();

        if (_contactReadService != null)
        {
            var summary = await _contactReadService.GetContactSummaryAsync(contactContactGuid, ct);
            if (summary != null)
            {
                contactDisplayName = summary.LegalNameEn;
                if (
                    !restrictedContactFields.Any(f =>
                        string.Equals(f, "email", StringComparison.OrdinalIgnoreCase)
                    )
                )
                {
                    email = summary.PrimaryEmail;
                }
            }
        }

        if (_contactRepository != null)
        {
            var contactRef = await _contactRepository.GetByPersonContactIdAsync(contactContactGuid, ct);
            if (
                contactRef != null
                && contactRef.TenantId == tenantId.Value
                && !contactRef.IsDeleted
            )
            {
                jobTitle = contactRef.JobTitleSnapshot;
            }
        }

        return Result<CrmDealContactRoleDto>.Success(
            new CrmDealContactRoleDto(
                Id: _idEncryption.Encrypt(roleEntity.Id),
                OpportunityId: _idEncryption.Encrypt(roleEntity.OpportunityId),
                CanonicalContactId: _idEncryption.Encrypt(roleEntity.CanonicalContactId),
                StakeholderRole: roleEntity.StakeholderRole,
                IsPrimary: roleEntity.IsPrimary,
                Notes: roleEntity.Notes,
                CreatedAt: roleEntity.CreatedAt,
                ContactDisplayName: contactDisplayName,
                Email: email,
                JobTitle: jobTitle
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
        guid = Guid.Empty;
        return false;
    }
}
