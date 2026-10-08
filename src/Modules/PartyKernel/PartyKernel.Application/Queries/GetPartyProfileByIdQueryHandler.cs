using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Returns the safe canonical identity and its matching profile. Repository query filters
/// scope Party and child rows to the caller's tenant.
/// </summary>
public sealed class GetPartyProfileByIdQueryHandler
    : IRequestHandler<GetPartyProfileByIdQuery, Result<PartyProfileResponse>>
{
    private readonly IPartyRepository _parties;
    private readonly IPartyPersonRepository _people;
    private readonly IPartyOrganizationRepository _organizations;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _localizer;

    public GetPartyProfileByIdQueryHandler(
        IPartyRepository parties,
        IPartyPersonRepository people,
        IPartyOrganizationRepository organizations,
        IIdEncryptionService idEncryption,
        ILocalizer localizer)
    {
        _parties = parties;
        _people = people;
        _organizations = organizations;
        _idEncryption = idEncryption;
        _localizer = localizer;
    }

    public async Task<Result<PartyProfileResponse>> Handle(GetPartyProfileByIdQuery request, CancellationToken ct)
    {
        var partyId = _idEncryption.TryDecrypt(request.Id);
        if (partyId is null || partyId == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.InvalidId, _localizer["entity.invalidId", new { entity = _localizer.Entity("party") }]);
        }

        var party = await _parties.GetByIdAsync(partyId.Value, ct);
        if (party is null || party.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("party"));
        }

        if (party.Type == PartyType.Person)
        {
            var profiles = await _people.FindAsync(person => person.PartyId == party.Id, ct);
            if (!profiles.Any(profile => profile.TenantId == party.TenantId))
            {
                return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("partyProfile"));
            }

            return new PartyProfileResponse(_idEncryption.Encrypt(party.Id), party.Type.ToString(), party.DisplayName, party.DisplayName, null);
        }

        var organizationProfiles = await _organizations.FindAsync(profile => profile.PartyId == party.Id, ct);
        var organization = organizationProfiles.FirstOrDefault(profile => profile.TenantId == party.TenantId);
        if (organization is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("partyProfile"));
        }

        return new PartyProfileResponse(_idEncryption.Encrypt(party.Id), party.Type.ToString(), party.DisplayName, null, organization.LegalName);
    }
}
