using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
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

    public GetCustomFieldsQueryHandler(
        ICustomFieldRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<CustomFieldListResponse>>> Handle(
        GetCustomFieldsQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.EntityTypeKey,
            ct);

        var dtos = _mapper.Map<List<CustomFieldListResponse>>(items);
        return new PagedResult<CustomFieldListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}
