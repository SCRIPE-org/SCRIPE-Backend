using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Mapping;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetPartyRelationshipsQuery
/// </summary>
public sealed class GetPartyRelationshipsQueryHandler
    : IRequestHandler<
        GetPartyRelationshipsQuery,
        Result<PagedResult<PartyRelationshipListResponse>>
    >
{
    private readonly IPartyRelationshipRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;

    public GetPartyRelationshipsQueryHandler(
        IPartyRelationshipRepository repository,
        SecureIdMapper ids,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _ids = ids;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<PartyRelationshipListResponse>>> Handle(
        GetPartyRelationshipsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var (items, totalCount) = request.PartyId.HasValue
            ? await _repository.GetPagedAsync(
                tenantId.Value,
                request.Page,
                request.PageSize,
                request.Search,
                request.PartyId,
                ct
            )
            : await _repository.GetPagedAsync(
                tenantId.Value,
                request.Page,
                request.PageSize,
                request.Search,
                ct
            );

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<PartyRelationshipListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
