using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Mapping;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetPartyOrganizationsQuery
/// </summary>
public sealed class GetPartyOrganizationsQueryHandler
    : IRequestHandler<
        GetPartyOrganizationsQuery,
        Result<PagedResult<PartyOrganizationListResponse>>
    >
{
    private readonly IPartyOrganizationRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetPartyOrganizationsQueryHandler(
        IPartyOrganizationRepository repository,
        SecureIdMapper ids,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _ids = ids;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<PartyOrganizationListResponse>>> Handle(
        GetPartyOrganizationsQuery request,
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
                "party-organizations",
                ct
            );
            if (restricted.Count > 0)
            {
                dtos = dtos.Select(d =>
                        d with
                        {
                            LegalName = restricted.Contains("LegalName")
                                ? string.Empty
                                : d.LegalName,
                            TaxId = restricted.Contains("TaxId") ? null : d.TaxId,
                        }
                    )
                    .ToList();
            }
        }

        return new PagedResult<PartyOrganizationListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
