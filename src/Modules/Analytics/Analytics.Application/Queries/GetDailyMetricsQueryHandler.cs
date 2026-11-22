using Analytics.Application.DTOs;
using Analytics.Domain.Interfaces;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;

namespace Analytics.Application.Queries;

/// <summary>Handler for <see cref="GetDailyMetricsQuery"/>.</summary>
/// <summary>
/// Represents the GetDailyMetricsQueryHandler type.
/// </summary>
public sealed class GetDailyMetricsQueryHandler
    : IRequestHandler<GetDailyMetricsQuery, Result<IReadOnlyList<AnalyticsDailyMetricResponse>>>
{
    private readonly IAnalyticsDailyMetricRepository _repository;
    private readonly ILocalizer _l;

    public GetDailyMetricsQueryHandler(
        IAnalyticsDailyMetricRepository repository,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _l = localizer;
    }

    public async Task<Result<IReadOnlyList<AnalyticsDailyMetricResponse>>> Handle(
        GetDailyMetricsQuery request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.EventName))
        {
            return Error.Validation(ErrorCodes.Required, _l["analytics.eventNameRequired"]);
        }

        if (request.FromDateUtc > request.ToDateUtc)
        {
            return Error.Validation(ErrorCodes.Range, _l["analytics.invalidDateRange"]);
        }

        // Upper bound on range size (same 366-day/1-year cap used for date-range
        // queries elsewhere in the codebase, e.g. GetCurrentTenantTransactionsQueryHandler).
        // AnalyticsDailyMetric is a daily rollup, so even the largest allowed range
        // returns on the order of ~366 rows for one event name, not an unbounded result
        // set — but an unbounded "from 2020 to 2099" query is still needless DB load an
        // authenticated admin could otherwise trigger on demand.
        if ((request.ToDateUtc - request.FromDateUtc).TotalDays > 366)
        {
            return Error.Validation(ErrorCodes.Range, _l["analytics.dateRangeTooLarge"]);
        }

        var buckets = await _repository.GetRangeAsync(
            request.EventName,
            request.FromDateUtc.Date,
            request.ToDateUtc.Date,
            ct
        );

        IReadOnlyList<AnalyticsDailyMetricResponse> dtos = buckets
            .Select(b => new AnalyticsDailyMetricResponse(
                b.EventName,
                b.BucketDateUtc,
                b.Count,
                b.ValueSum,
                b.ValueMin,
                b.ValueMax,
                b.LastEventAt
            ))
            .ToList();

        return Result.Success(dtos);
    }
}
