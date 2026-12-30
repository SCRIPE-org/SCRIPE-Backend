using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Contacts.Application.DTOs;
using Contacts.Application.Mapping;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;

namespace Contacts.Application.Queries;

/// <summary>
/// Handler for GetContactsQuery
/// </summary>
public sealed class GetContactsQueryHandler
    : IRequestHandler<GetContactsQuery, Result<PagedResult<ContactListResponse>>>
{
    private readonly IContactRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser? _currentUser;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetContactsQueryHandler(
        IContactRepository repository,
        SecureIdMapper ids,
        ICurrentUser? currentUser = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _ids = ids;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<ContactListResponse>>> Handle(
        GetContactsQuery request,
        CancellationToken ct
    )
    {
        ContactType? typeFilter = null;
        if (
            !string.IsNullOrWhiteSpace(request.Type)
            && !string.Equals(request.Type.Trim(), "All", StringComparison.OrdinalIgnoreCase)
            && Enum.TryParse<ContactType>(request.Type.Trim(), ignoreCase: true, out var parsedType)
        )
        {
            typeFilter = parsedType;
        }

        var canViewPeople = _currentUser is null || _currentUser.HasPermission("person-profiles.view");
        var canViewOrgs =
            _currentUser is null || _currentUser.HasPermission("organization-profiles.view");
        var canViewContacts =
            _currentUser is null || _currentUser.HasPermission("contact-points.view");
        var canViewRoles = _currentUser is null || _currentUser.HasPermission("contact-roles.view");

        var contactRestrictions = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("contact-points", ct)
            : [];
        var personRestrictions = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("person-profiles", ct)
            : [];
        var orgRestrictions = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("organization-profiles", ct)
            : [];

        var contactValueRestricted = !canViewContacts || contactRestrictions.Contains("Value");
        var fullNameRestricted = !canViewPeople || personRestrictions.Contains("FullName");
        var legalNameRestricted = !canViewOrgs || orgRestrictions.Contains("LegalName");
        var taxIdRestricted = !canViewOrgs || orgRestrictions.Contains("TaxId");

        var (items, totalCount) =
            taxIdRestricted
                ? await _repository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    typeFilter,
                    request.SortBy,
                    !contactValueRestricted,
                    !taxIdRestricted,
                    ct
                )
            : (
                typeFilter.HasValue
                || !string.IsNullOrWhiteSpace(request.SortBy)
                || contactValueRestricted
            )
                ? await _repository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    typeFilter,
                    request.SortBy,
                    !contactValueRestricted,
                    ct
                )
            : await _repository.GetPagedAsync(request.Page, request.PageSize, request.Search, ct);

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        if (items.Count > 0 && dtos.Count == items.Count)
        {
            var summaries = await _repository.GetDirectorySummariesAsync(
                items.Select(i => i.Id).ToList(),
                ct
            );

            if (summaries.Count > 0)
            {
                for (var i = 0; i < items.Count; i++)
                {
                    if (summaries.TryGetValue(items[i].Id, out var summary))
                    {
                        dtos[i] = dtos[i] with
                        {
                            FullName = fullNameRestricted ? null : summary.FullName,
                            LegalName = legalNameRestricted ? null : summary.LegalName,
                            PrimaryPhone = contactValueRestricted ? null : summary.PrimaryPhone,
                            PrimaryEmail = contactValueRestricted ? null : summary.PrimaryEmail,
                            Roles = canViewRoles ? summary.Roles : null,
                        };
                    }
                }
            }
        }

        return new PagedResult<ContactListResponse>(dtos, totalCount, request.Page, request.PageSize);
    }
}
