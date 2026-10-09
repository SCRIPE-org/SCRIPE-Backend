using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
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
    private readonly IPartyTenantUsageStore _partyUsage;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public CreateOrganizationCommandHandler(
        IPartyRepository parties,
        IPartyOrganizationRepository organizations,
        IPartyTenantUsageStore partyUsage,
        IPartyKernelUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker)
    {
        _parties = parties;
        _organizations = organizations;
        _partyUsage = partyUsage;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<string>> Handle(CreateOrganizationCommand request, CancellationToken ct)
    {
        if (!_currentUser.TenantId.HasValue || _currentUser.TenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var tenantId = _currentUser.TenantId.Value;
        var maxParties = await _featureChecker.GetLimitAsync(tenantId, "PartyKernel.Parties.MaxPerTenant", ct);
        if (!await _partyUsage.TryReserveAsync(tenantId, maxParties, ct))
        {
            return Error.Validation(ErrorCodes.QuotaExceeded, $"Maximum party profiles limit reached ({maxParties}).");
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
        var saveOutcome = await _unitOfWork.SavePartyCreateChangesAsync(ct);
        if (saveOutcome == PartyCreateSaveOutcome.QuotaChangedConcurrently)
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                "The maximum party profiles limit was reached by a concurrent create.");
        }

        return _idEncryption.Encrypt(party.Id);
    }
}
