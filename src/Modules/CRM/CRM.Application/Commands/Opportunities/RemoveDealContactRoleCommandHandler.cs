using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Handler for <see cref="RemoveDealContactRoleCommand"/> enforcing tenant and D4/B record visibility on the parent opportunity.
/// </summary>
public sealed class RemoveDealContactRoleCommandHandler
    : IRequestHandler<RemoveDealContactRoleCommand, Result<bool>>
{
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public RemoveDealContactRoleCommandHandler(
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

    public async Task<Result<bool>> Handle(
        RemoveDealContactRoleCommand request,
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
            !TryResolveGuid(request.OpportunityId, out var oppId)
            || !TryResolveGuid(request.RoleId, out var roleGuid)
        )
        {
            return Error.NotFound("NotFound", "Contact role was not found.");
        }

        var opportunity = await _opportunityRepository.GetByIdAsync(oppId, ct);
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

        var removed = await _opportunityRepository.RemoveContactRoleAsync(oppId, roleGuid, ct);
        if (!removed)
        {
            return Error.NotFound("NotFound", "Contact role was not found.");
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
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
