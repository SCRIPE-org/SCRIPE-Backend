using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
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
    private readonly ICurrentUser _currentUser;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ILocalizer _localizer;

    public GetPartyProfileByIdQueryHandler(
        IPartyRepository parties,
        IPartyPersonRepository people,
        IPartyOrganizationRepository organizations,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ILocalizer localizer
    )
    {
        _parties = parties;
        _people = people;
        _organizations = organizations;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _localizer = localizer;
    }

    public async Task<Result<PartyProfileResponse>> Handle(
        GetPartyProfileByIdQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var partyId = request.Id;
        if (partyId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _localizer["entity.invalidId", new { entity = _localizer.Entity("party") }]
            );
        }

        var party = await _parties.GetByIdAsync(partyId, ct);
        if (party is null || party.IsDeleted || party.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("party"));
        }

        var partyRestrictions = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "parties",
            ct
        );
        var displayName = partyRestrictions.Contains(nameof(party.DisplayName))
            ? null
            : party.DisplayName;

        if (party.Type == PartyType.Person)
        {
            if (!_currentUser.HasPermissionForTenant("party-people.view", party.TenantId))
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Viewing the Person profile is not permitted."
                );
            }

            var person = await _people.GetByPartyIdAsync(party.Id, ct);
            if (person is null || person.TenantId != party.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("partyProfile"));
            }

            var personRestrictions = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
                "party-people",
                ct
            );
            var fullName = personRestrictions.Contains(nameof(person.FullName))
                ? null
                : person.FullName;
            if (
                fullName is null
                && string.Equals(displayName, person.FullName, StringComparison.Ordinal)
            )
            {
                // Party.DisplayName defaults to the entered Person FullName. Do not let the
                // duplicate root field bypass a FullName field restriction.
                displayName = null;
            }
            var givenName =
                personRestrictions.Contains(nameof(person.GivenName))
                || personRestrictions.Contains(nameof(person.FirstName))
                    ? null
                    : (person.GivenName ?? person.FirstName);
            var middleNames = personRestrictions.Contains(nameof(person.MiddleNames))
                ? null
                : person.MiddleNames;
            var familyName =
                personRestrictions.Contains(nameof(person.FamilyName))
                || personRestrictions.Contains(nameof(person.LastName))
                    ? null
                    : (person.FamilyName ?? person.LastName);
            return new PartyProfileResponse(
                _idEncryption.Encrypt(party.Id),
                party.Type.ToString(),
                displayName,
                fullName,
                null,
                party.RowVersion,
                givenName,
                middleNames,
                familyName,
                party.CreatedAt,
                party.ModifiedAt ?? person.ModifiedAt
            );
        }

        if (
            party.Type != PartyType.Organization
            || !_currentUser.HasPermissionForTenant("party-organizations.view", party.TenantId)
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Viewing the Organization profile is not permitted."
            );
        }

        var organization = await _organizations.GetByPartyIdAsync(party.Id, ct);
        if (organization is null || organization.TenantId != party.TenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("partyProfile"));
        }

        var organizationRestrictions = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "party-organizations",
            ct
        );
        var legalName = organizationRestrictions.Contains(nameof(organization.LegalName))
            ? null
            : organization.LegalName;
        if (
            legalName is null
            && string.Equals(displayName, organization.LegalName, StringComparison.Ordinal)
        )
        {
            displayName = null;
        }

        return new PartyProfileResponse(
            _idEncryption.Encrypt(party.Id),
            party.Type.ToString(),
            displayName,
            null,
            legalName,
            party.RowVersion,
            null,
            null,
            null,
            party.CreatedAt,
            party.ModifiedAt ?? organization.ModifiedAt
        );
    }
}
