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
/// Creates a tenant-owned Person Party and profile with one SaveChanges call. EF Core
/// wraps a relational SaveChanges in a transaction, so either both inserts commit or neither does.
/// </summary>
public sealed class CreatePersonCommandHandler : IRequestHandler<CreatePersonCommand, Result<string>>
{
    private readonly IPartyRepository _parties;
    private readonly IPartyPersonRepository _people;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public CreatePersonCommandHandler(
        IPartyRepository parties,
        IPartyPersonRepository people,
        IPartyKernelUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker)
    {
        _parties = parties;
        _people = people;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<string>> Handle(CreatePersonCommand request, CancellationToken ct)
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
            Type = PartyType.Person,
            DisplayName = request.FullName
        };
        var person = new PartyPerson
        {
            TenantId = tenantId,
            PartyId = partyId,
            // The legacy schema requires both fields. Keep the complete entered name in the
            // existing 150-character name slot and leave FamilyName empty; never fabricate or split it.
            FirstName = request.FullName,
            LastName = string.Empty,
            DateOfBirth = request.DateOfBirth,
            IsMinor = request.IsMinor
        };

        await _parties.AddAsync(party, ct);
        await _people.AddAsync(person, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(party.Id);
    }
}
