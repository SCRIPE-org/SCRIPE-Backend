using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Analytics.Application.DTOs;
using Analytics.Domain.Interfaces;

namespace Analytics.Application.Queries;

/// <summary>Handler for <see cref="GetDailyMetricsQuery"/>.</summary>
public sealed class GetDailyMetricsQueryHandler
    : IRequestHandler<GetDailyMetricsQuery, Result<IReadOnlyList<AnalyticsDailyMetricResponse>>>
{
    private readonly IAnalyticsDailyMetricRepository _repository;
    private readonly ILocalizer _l;

    public GetDailyMetricsQueryHandler(IAnalyticsDailyMetricRepository repository, ILocalizer localizer)
    {
        _repository = repository;
        _l = localizer;
    }

    public async Task<Result<IReadOnlyList<AnalyticsDailyMetricResponse>>> Handle(
        GetDailyMetricsQuery request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.EventName))
        {
            return Error.Validation(ErrorCodes.Required, _l["analytics.eventNameRequired"]);
        }

        if (request.FromDateUtc > request.ToDateUtc)
        {
            return Error.Validation(ErrorCodes.Range, _l["analytics.invalidDateRange"]);
        }

        var buckets = await _repository.GetRangeAsync(
            request.EventName, request.FromDateUtc.Date, request.ToDateUtc.Date, ct);

        IReadOnlyList<AnalyticsDailyMetricResponse> dtos = buckets
            .Select(b => new AnalyticsDailyMetricResponse(
                b.EventName, b.BucketDateUtc, b.Count, b.ValueSum, b.ValueMin, b.ValueMax, b.LastEventAt))
            .ToList();

        return Result.Success(dtos);
    }
}
