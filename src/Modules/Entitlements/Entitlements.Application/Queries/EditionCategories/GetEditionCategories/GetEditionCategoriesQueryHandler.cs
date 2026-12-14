using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.EditionCategories.GetEditionCategories;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.EditionCategories.GetEditionCategories;

/// <summary>
/// Handler for getting a paginated list of EditionCategories.
/// </summary>
public sealed class GetEditionCategoriesQueryHandler
    : IRequestHandler<GetEditionCategoriesQuery, Result<PagedResult<EditionCategoryListResponse>>>
{
    private readonly IEditionCategoryRepository _repository;
    private readonly IMapper _mapper;

    public GetEditionCategoriesQueryHandler(IEditionCategoryRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<EditionCategoryListResponse>>> Handle(
        GetEditionCategoriesQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct
        );

        var dtos = _mapper.Map<List<EditionCategoryListResponse>>(items);

        return new PagedResult<EditionCategoryListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
