using Analytics.Application.Queries;
using Analytics.Domain.Entities;
using Analytics.Domain.Interfaces;
using AstraFlow.Assertions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Analytics.Application.Tests.Queries;

public sealed class GetDailyMetricsQueryHandlerTests
{
    private readonly IAnalyticsDailyMetricRepository _repository =
        Substitute.For<IAnalyticsDailyMetricRepository>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetDailyMetricsQueryHandler _handler;

    public GetDailyMetricsQueryHandlerTests()
    {
        _handler = new GetDailyMetricsQueryHandler(_repository, _l);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenEventNameMissing()
    {
        var result = await _handler.Handle(
            new GetDailyMetricsQuery("   ", DateTime.UtcNow.Date, DateTime.UtcNow.Date),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenFromIsAfterTo()
    {
        var today = DateTime.UtcNow.Date;

        var result = await _handler.Handle(
            new GetDailyMetricsQuery("booking.created", today, today.AddDays(-1)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenRangeExceeds366Days()
    {
        // Upper-bound guard (Analytics forensic audit §4/item 9): GetDailyMetrics
        // previously accepted any range once from <= to, letting an authenticated
        // admin request a many-decade span in one call.
        var from = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = from.AddDays(367);

        var result = await _handler.Handle(
            new GetDailyMetricsQuery("booking.created", from, to),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _repository
            .DidNotReceive()
            .GetRangeAsync(
                Arg.Any<string>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldSucceed_WhenRangeIsExactly366Days()
    {
        var from = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = from.AddDays(366);
        _repository
            .GetRangeAsync("booking.created", from.Date, to.Date, Arg.Any<CancellationToken>())
            .Returns(new List<AnalyticsDailyMetric>());

        var result = await _handler.Handle(
            new GetDailyMetricsQuery("booking.created", from, to),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }
}
