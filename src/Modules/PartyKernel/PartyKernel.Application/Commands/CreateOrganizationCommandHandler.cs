using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Creates a tenant-owned Organization Party and profile with one relational SaveChanges transaction.
/// </summary>
public sealed class CreateOrganizationCommandHandler : IRequestHandler<CreateOrganizationCommand, Result<string>>
{
    private readonly IPartyRepository _parties;
    private readonly IPartyOrganizationRepository _organizations;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public CreateOrganizationCommandHandler(
        IPartyRepository parties,
        IPartyOrganizationRepository organizations,
        IPartyKernelUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker)
    {
        _parties = parties;
        _organizations = organizations;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<string>> Handle(CreateOrganizationCommand request, CancellationToken ct)
    {
        if (!_currentUser.TenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var tenantId = _currentUser.TenantId.Value;
        var maxParties = await _featureChecker.GetLimitAsync(tenantId, "PartyKernel.Parties.MaxPerTenant", ct);
        if (maxParties >= 0)
        {
            var currentCount = await _parties.CountAsync(x => x.TenantId == tenantId && !x.IsDeleted, ct);
            if (currentCount >= maxParties)
            {
                return Error.Validation(ErrorCodes.ValidationFailed, $"Maximum party profiles limit reached ({maxParties}).");
            }
        }

        var partyId = Guid.NewGuid();
        var party = new Party
        {
            Id = partyId,
            TenantId = tenantId,
            Type = PartyType.Organization,
            DisplayName = string.IsNullOrWhiteSpace(request.DisplayName) ? request.LegalName : request.DisplayName
        };
        var organization = new PartyOrganization
        {
            TenantId = tenantId,
            PartyId = partyId,
            LegalName = request.LegalName
        };

        await _parties.AddAsync(party, ct);
        await _organizations.AddAsync(organization, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(party.Id);
    }
}
