using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Mapping;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetPartyPeopleQuery
/// </summary>
public sealed class GetPartyPeopleQueryHandler
    : IRequestHandler<GetPartyPeopleQuery, Result<PagedResult<PartyPersonListResponse>>>
{
    private readonly IPartyPersonRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetPartyPeopleQueryHandler(
        IPartyPersonRepository repository,
        SecureIdMapper ids,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _ids = ids;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<PartyPersonListResponse>>> Handle(
        GetPartyPeopleQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = request.PartyId.HasValue
            ? await _repository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                request.PartyId,
                ct
            )
            : await _repository.GetPagedAsync(request.Page, request.PageSize, request.Search, ct);

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        if (_restrictedFieldsResolver is not null && dtos.Count > 0)
        {
            var restricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
                "party-people",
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

        return new PagedResult<PartyPersonListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
