using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetShiftTemplatesQueryHandler
    : IRequestHandler<GetShiftTemplatesQuery, Result<PagedResult<ShiftTemplateListResponse>>>
{
    private readonly IShiftTemplateRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetShiftTemplatesQueryHandler(
        IShiftTemplateRepository repository,
        SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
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

        var dtos = items.Select(x => x.ToListResponse(_ids)).ToList();
        return new PagedResult<ShiftTemplateListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}
