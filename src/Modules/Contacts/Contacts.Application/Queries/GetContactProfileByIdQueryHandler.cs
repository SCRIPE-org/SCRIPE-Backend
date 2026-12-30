using AstraFlow.Mediator;
using Contacts.Application.DTOs;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Contacts.Application.Queries;

/// <summary>
/// Returns the safe canonical identity and its matching profile. Repository query filters
/// scope Contact and child rows to the caller's tenant.
/// </summary>
public sealed class GetContactProfileByIdQueryHandler
    : IRequestHandler<GetContactProfileByIdQuery, Result<ContactProfileResponse>>
{
    private readonly IContactRepository _contacts;
    private readonly IPersonProfileRepository _people;
    private readonly IOrganizationProfileRepository _organizations;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ILocalizer _localizer;

    public GetContactProfileByIdQueryHandler(
        IContactRepository contacts,
        IPersonProfileRepository people,
        IOrganizationProfileRepository organizations,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ILocalizer localizer
    )
    {
        _contacts = contacts;
        _people = people;
        _organizations = organizations;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _localizer = localizer;
    }

    public async Task<Result<ContactProfileResponse>> Handle(
        GetContactProfileByIdQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var contactId = request.Id;
        if (contactId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _localizer["entity.invalidId", new { entity = _localizer.Entity("contact") }]
            );
        }

        var contact = await _contacts.GetByIdAsync(contactId, ct);
        if (contact is null || contact.IsDeleted || contact.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("contact"));
        }

        var contactRestrictions = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "contacts",
            ct
        );
        var displayName = contactRestrictions.Contains(nameof(contact.DisplayName))
            ? null
            : contact.DisplayName;

        if (contact.Type == ContactType.Person)
        {
            if (!_currentUser.HasPermissionForTenant("person-profiles.view", contact.TenantId))
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Viewing the Person profile is not permitted."
                );
            }

            var person = await _people.GetByContactIdAsync(contact.Id, ct);
            if (person is null || person.TenantId != contact.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("contactProfile"));
            }

            var personRestrictions = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
                "person-profiles",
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
                // Contact.DisplayName defaults to the entered Person FullName. Do not let the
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
            return new ContactProfileResponse(
                _idEncryption.Encrypt(contact.Id),
                contact.Type.ToString(),
                displayName,
                fullName,
                null,
                contact.RowVersion,
                givenName,
                middleNames,
                familyName,
                contact.CreatedAt,
                contact.ModifiedAt ?? person.ModifiedAt
            );
        }

        if (
            contact.Type != ContactType.Organization
            || !_currentUser.HasPermissionForTenant("organization-profiles.view", contact.TenantId)
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Viewing the Organization profile is not permitted."
            );
        }

        var organization = await _organizations.GetByContactIdAsync(contact.Id, ct);
        if (organization is null || organization.TenantId != contact.TenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("contactProfile"));
        }

        var organizationRestrictions = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "organization-profiles",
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

        return new ContactProfileResponse(
            _idEncryption.Encrypt(contact.Id),
            contact.Type.ToString(),
            displayName,
            null,
            legalName,
            contact.RowVersion,
            null,
            null,
            null,
            contact.CreatedAt,
            contact.ModifiedAt ?? organization.ModifiedAt
        );
    }
}
