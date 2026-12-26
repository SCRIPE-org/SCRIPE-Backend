using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Contacts.Application.DTOs;
using Contacts.Application.Mapping;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Contacts.Application.Queries;

/// <summary>
/// Handler for GetPersonProfilesQuery
/// </summary>
public sealed class GetPersonProfilesQueryHandler
    : IRequestHandler<GetPersonProfilesQuery, Result<PagedResult<PersonProfileListResponse>>>
{
    private readonly IPersonProfileRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetPersonProfilesQueryHandler(
        IPersonProfileRepository repository,
        SecureIdMapper ids,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _ids = ids;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<PersonProfileListResponse>>> Handle(
        GetPersonProfilesQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = request.ContactId.HasValue
            ? await _repository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                request.ContactId,
                ct
            )
            : await _repository.GetPagedAsync(request.Page, request.PageSize, request.Search, ct);

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        if (_restrictedFieldsResolver is not null && dtos.Count > 0)
        {
            var restricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
                "person-profiles",
                ct
            );
            if (restricted.Count > 0)
            {
                dtos = dtos.Select(d =>
                        d with
                        {
                            FirstName = restricted.Contains("FirstName") ? null : d.FirstName,
                            LastName = restricted.Contains("LastName") ? null : d.LastName,
                            FullName = restricted.Contains("FullName") ? null : d.FullName,
                            GivenName = restricted.Contains("GivenName") ? null : d.GivenName,
                            MiddleNames = restricted.Contains("MiddleNames") ? null : d.MiddleNames,
                            FamilyName = restricted.Contains("FamilyName") ? null : d.FamilyName,
                            DateOfBirth = restricted.Contains("DateOfBirth") ? null : d.DateOfBirth,
                            IsMinor = !restricted.Contains("IsMinor") && d.IsMinor,
                        }
                    )
                    .ToList();
            }
        }

        return new PagedResult<PersonProfileListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
