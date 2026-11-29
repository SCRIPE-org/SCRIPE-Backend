using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetShiftTemplatesQueryHandler
    : IRequestHandler<GetShiftTemplatesQuery, Result<PagedResult<ShiftTemplateListResponse>>>
{
    private readonly IShiftTemplateRepository _repository;
    private readonly IMapper _mapper;

    public GetShiftTemplatesQueryHandler(
        IShiftTemplateRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<ShiftTemplateListResponse>>> Handle(
        GetShiftTemplatesQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            ct);

        var dtos = _mapper.Map<List<ShiftTemplateListResponse>>(items);
        return new PagedResult<ShiftTemplateListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}
