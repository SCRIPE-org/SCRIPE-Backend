using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for GetCustomFieldsQuery
/// </summary>
public sealed class GetCustomFieldsQueryHandler
    : IRequestHandler<GetCustomFieldsQuery, Result<PagedResult<CustomFieldListResponse>>>
{
    private readonly ICustomFieldRepository _repository;
    private readonly IMapper _mapper;
    private readonly ICustomFieldScopePolicy _scopePolicy;

    public GetCustomFieldsQueryHandler(
        ICustomFieldRepository repository,
        IMapper mapper,
        ICustomFieldScopePolicy scopePolicy
    )
    {
        _repository = repository;
        _mapper = mapper;
        _scopePolicy = scopePolicy;
    }

    public async Task<Result<PagedResult<CustomFieldListResponse>>> Handle(
        GetCustomFieldsQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.EntityTypeKey,
            ct
        );

        var dtos = _mapper.Map<List<CustomFieldListResponse>>(items);
        for (var index = 0; index < dtos.Count; index++)
        {
            var scope = _scopePolicy.ResolveExistingScope(items[index]);
            dtos[index] = dtos[index] with
            {
                Scope = scope.Scope,
                IsGlobal = scope.IsGloballyAvailable,
                IsInherited = scope.IsInherited,
                CanManage = scope.CanManage,
            };
        }

        return new PagedResult<CustomFieldListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
