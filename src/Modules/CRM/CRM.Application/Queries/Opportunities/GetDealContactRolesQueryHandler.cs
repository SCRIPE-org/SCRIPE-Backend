using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Opportunities;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Opportunities;

/// <summary>
/// Handler for <see cref="GetDealContactRolesQuery"/> enforcing tenant and D4/B record visibility on the parent opportunity.
/// </summary>
public sealed class GetDealContactRolesQueryHandler
    : IRequestHandler<GetDealContactRolesQuery, Result<IReadOnlyList<CrmDealContactRoleDto>>>
{
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetDealContactRolesQueryHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _opportunityRepository = opportunityRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<CrmDealContactRoleDto>>> Handle(
        GetDealContactRolesQuery request,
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

        var roles = await _opportunityRepository.GetContactRolesAsync(oppId, ct);
        IReadOnlyList<CrmDealContactRoleDto> dtos = roles
            .Select(role => new CrmDealContactRoleDto(
                Id: _idEncryption.Encrypt(role.Id),
                OpportunityId: _idEncryption.Encrypt(role.OpportunityId),
                ContactPartyId: _idEncryption.Encrypt(role.ContactPartyId),
                StakeholderRole: role.StakeholderRole,
                IsPrimary: role.IsPrimary,
                Notes: role.Notes,
                CreatedAt: role.CreatedAt
            ))
            .ToList();

        return Result<IReadOnlyList<CrmDealContactRoleDto>>.Success(dtos);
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
