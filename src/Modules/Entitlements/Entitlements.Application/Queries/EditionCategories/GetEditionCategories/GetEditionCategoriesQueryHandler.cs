using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.EditionCategories.GetEditionCategories;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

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
        var query = _repository.AsNoTracking().Where(c => !c.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = $"%{request.Search}%";
            query = query.Where(c =>
                EF.Functions.Like(c.Name, search)
                || EF.Functions.Like(c.DisplayNameEn, search)
                || (c.DisplayNameAr != null && EF.Functions.Like(c.DisplayNameAr, search))
            );
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.DisplayNameEn)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        var dtos = _mapper.Map<List<EditionCategoryListResponse>>(items);

        return new PagedResult<EditionCategoryListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
