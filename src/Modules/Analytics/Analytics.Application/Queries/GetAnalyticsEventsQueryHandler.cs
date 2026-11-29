using Analytics.Application.DTOs;
using Analytics.Application.Mapping;
using Analytics.Domain.Interfaces;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Analytics.Application.Queries;

/// <summary>Handler for <see cref="GetAnalyticsEventsQuery"/>.</summary>
/// <summary>
/// Represents the GetAnalyticsEventsQueryHandler type.
/// </summary>
public sealed class GetAnalyticsEventsQueryHandler
    : IRequestHandler<GetAnalyticsEventsQuery, Result<PagedResult<AnalyticsEventResponse>>>
{
    private readonly IAnalyticsEventRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetAnalyticsEventsQueryHandler(IAnalyticsEventRepository repository, SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
    }

    public async Task<Result<PagedResult<AnalyticsEventResponse>>> Handle(
        GetAnalyticsEventsQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.EventName,
            ct
        );

        var dtos = items.Select(item => item.ToResponse(_ids)).ToList();
        return new PagedResult<AnalyticsEventResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
