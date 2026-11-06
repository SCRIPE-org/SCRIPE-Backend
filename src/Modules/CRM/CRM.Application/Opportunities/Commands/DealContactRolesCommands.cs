using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using FluentValidation;

namespace CRM.Application.Opportunities.Commands;

public sealed record CrmDealContactRoleDto(
    string Id,
    string OpportunityId,
    string ContactPartyId,
    string StakeholderRole,
    bool IsPrimary,
    string? Notes,
    DateTime CreatedAt
);

public sealed record AddDealContactRoleRequestDto(
    string? ContactPartyId = null,
    string StakeholderRole = "DecisionMaker",
    bool IsPrimary = false,
    string? Notes = null
);

public sealed record GetDealContactRolesQuery(
    string OpportunityId
) : IRequest<Result<IReadOnlyList<CrmDealContactRoleDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}

public sealed record AddDealContactRoleCommand(
    string OpportunityId,
    string? ContactPartyId,
    string StakeholderRole = "DecisionMaker",
    bool IsPrimary = false,
    string? Notes = null,
    string? IdempotencyKey = null
) : IRequest<Result<CrmDealContactRoleDto>>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}

public sealed class AddDealContactRoleCommandValidator : AbstractValidator<AddDealContactRoleCommand>
{
    public AddDealContactRoleCommandValidator()
    {
        RuleFor(x => x.OpportunityId).NotEmpty();
        RuleFor(x => x.StakeholderRole).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}

public sealed record RemoveDealContactRoleCommand(
    string OpportunityId,
    string RoleId,
    string? IdempotencyKey = null
) : IRequest<Result<bool>>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}

public sealed class RemoveDealContactRoleCommandValidator : AbstractValidator<RemoveDealContactRoleCommand>
{
    public RemoveDealContactRoleCommandValidator()
    {
        RuleFor(x => x.OpportunityId).NotEmpty();
        RuleFor(x => x.RoleId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}

public sealed class DealContactRolesHandlers :
    IRequestHandler<GetDealContactRolesQuery, Result<IReadOnlyList<CrmDealContactRoleDto>>>,
    IRequestHandler<AddDealContactRoleCommand, Result<CrmDealContactRoleDto>>,
    IRequestHandler<RemoveDealContactRoleCommand, Result<bool>>
{
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public DealContactRolesHandlers(
        ICrmOpportunityRepository opportunityRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption)
    {
        _opportunityRepository = opportunityRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<CrmDealContactRoleDto>>> Handle(GetDealContactRolesQuery request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        }

        if (!TryResolveGuid(request.OpportunityId, out var oppId))
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var roles = await _opportunityRepository.GetContactRolesAsync(oppId, ct);
        IReadOnlyList<CrmDealContactRoleDto> dtos = roles.Select(MapToDto).ToList();
        return Result<IReadOnlyList<CrmDealContactRoleDto>>.Success(dtos);
    }


    public async Task<Result<CrmDealContactRoleDto>> Handle(AddDealContactRoleCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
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

        Guid contactPartyGuid;
        if (!string.IsNullOrWhiteSpace(request.ContactPartyId) && TryResolveGuid(request.ContactPartyId, out var parsedParty))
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
            Notes = request.Notes?.Trim()
        };

        if (request.IsPrimary || string.IsNullOrWhiteSpace(opportunity.PrimaryContactRole))
        {
            opportunity.PrimaryContactRole = roleEntity.StakeholderRole;
            opportunity.AdvanceRowVersion();
        }

        await _opportunityRepository.AddContactRoleAsync(roleEntity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<CrmDealContactRoleDto>.Success(MapToDto(roleEntity));
    }

    public async Task<Result<bool>> Handle(RemoveDealContactRoleCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        }

        if (!TryResolveGuid(request.OpportunityId, out var oppId) || !TryResolveGuid(request.RoleId, out var roleGuid))
        {
            return Error.NotFound("NotFound", "Contact role was not found.");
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

    private CrmDealContactRoleDto MapToDto(CrmDealContactRole role) => new(
        Id: _idEncryption.Encrypt(role.Id),
        OpportunityId: _idEncryption.Encrypt(role.OpportunityId),
        ContactPartyId: _idEncryption.Encrypt(role.ContactPartyId),
        StakeholderRole: role.StakeholderRole,
        IsPrimary: role.IsPrimary,
        Notes: role.Notes,
        CreatedAt: role.CreatedAt
    );
}
