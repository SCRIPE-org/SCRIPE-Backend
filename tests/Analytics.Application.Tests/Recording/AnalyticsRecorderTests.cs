using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Analytics.Application.Abstractions;
using Analytics.Application.Recording;
using Analytics.Domain.Entities;
using Analytics.Domain.Interfaces;
using Analytics.Infrastructure.Recording;
using FluentAssertions;
using NSubstitute;

namespace Analytics.Application.Tests.Recording;

public sealed class AnalyticsRecorderTests
{
    private readonly IAnalyticsEventRepository _events = Substitute.For<IAnalyticsEventRepository>();
    private readonly IAnalyticsDailyMetricRepository _metrics = Substitute.For<IAnalyticsDailyMetricRepository>();
    private readonly IAnalyticsUnitOfWork _unitOfWork = Substitute.For<IAnalyticsUnitOfWork>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly AnalyticsRecorder _recorder;

    public AnalyticsRecorderTests()
    {
        _recorder = new AnalyticsRecorder(
            _events, _metrics, _unitOfWork, _entityTypes, _currentUser, _l);
    }

    private static RecordAnalyticsEvent ValidEvent(
        string name = "booking.created",
        string? subjectKey = null,
        decimal? value = null,
        string? idempotencyKey = null,
        DateTime? occurredAt = null) =>
        new()
        {
            EventName = name,
            SourceModule = "Facility",
            SubjectEntityTypeKey = subjectKey,
            SubjectEntityId = subjectKey is null ? null : Guid.NewGuid(),
            Value = value,
            IdempotencyKey = idempotencyKey,
            OccurredAt = occurredAt,
        };

    [Fact]
    public async Task RecordAsync_ShouldAppendEvent_AndReturnId()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());

        var result = await _recorder.RecordAsync(ValidEvent(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _events.Received(1).AddAsync(Arg.Any<AnalyticsEvent>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordAsync_ShouldStampCurrentTenant()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        AnalyticsEvent? captured = null;
        await _events.AddAsync(Arg.Do<AnalyticsEvent>(e => captured = e), Arg.Any<CancellationToken>());

        await _recorder.RecordAsync(ValidEvent(), CancellationToken.None);

        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task RecordAsync_ShouldFail_WhenEventNameMissing()
    {
        var result = await _recorder.RecordAsync(
            ValidEvent() with { EventName = "  " }, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
        await _events.DidNotReceive().AddAsync(Arg.Any<AnalyticsEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordAsync_ShouldFail_WhenSourceModuleMissing()
    {
        var result = await _recorder.RecordAsync(
            ValidEvent() with { SourceModule = "" }, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public async Task RecordAsync_ShouldValidateSubjectKey_AgainstRegistry()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _entityTypes.IsRegistered("facility.booking").Returns(false);

        var result = await _recorder.RecordAsync(
            ValidEvent(subjectKey: "facility.booking"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _events.DidNotReceive().AddAsync(Arg.Any<AnalyticsEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordAsync_ShouldAllowRegisteredSubjectKey()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _entityTypes.IsRegistered("facility.booking").Returns(true);

        var result = await _recorder.RecordAsync(
            ValidEvent(subjectKey: "facility.booking"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task RecordAsync_ShouldBeIdempotent_ReturningExistingId()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        var existing = new AnalyticsEvent { Id = Guid.NewGuid() };
        _events.GetByIdempotencyKeyAsync("k-123", Arg.Any<CancellationToken>()).Returns(existing);

        var result = await _recorder.RecordAsync(
            ValidEvent(idempotencyKey: "k-123"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(existing.Id);
        // No new append, no projection fold, no commit on idempotent hit.
        await _events.DidNotReceive().AddAsync(Arg.Any<AnalyticsEvent>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordAsync_ShouldCreateNewDailyBucket_WhenNoneExists()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        var occurred = new DateTime(2026, 7, 14, 9, 30, 0, DateTimeKind.Utc);
        _metrics.GetBucketAsync("booking.created", occurred.Date, Arg.Any<CancellationToken>())
            .Returns((AnalyticsDailyMetric?)null);

        AnalyticsDailyMetric? bucket = null;
        await _metrics.AddAsync(Arg.Do<AnalyticsDailyMetric>(b => bucket = b), Arg.Any<CancellationToken>());

        await _recorder.RecordAsync(
            ValidEvent(value: 250m, occurredAt: occurred), CancellationToken.None);

        bucket.Should().NotBeNull();
        bucket!.Count.Should().Be(1);
        bucket.BucketDateUtc.Should().Be(occurred.Date);
        bucket.ValueSum.Should().Be(250m);
        bucket.ValueMin.Should().Be(250m);
        bucket.ValueMax.Should().Be(250m);
    }

    [Fact]
    public async Task RecordAsync_ShouldFoldIntoExistingDailyBucket()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        var occurred = new DateTime(2026, 7, 14, 12, 0, 0, DateTimeKind.Utc);
        var bucket = new AnalyticsDailyMetric
        {
            Id = Guid.NewGuid(),
            EventName = "booking.created",
            BucketDateUtc = occurred.Date,
            Count = 2,
            ValueSum = 100m,
            ValueMin = 40m,
            ValueMax = 60m,
            LastEventAt = occurred.AddHours(-2),
        };
        _metrics.GetBucketAsync("booking.created", occurred.Date, Arg.Any<CancellationToken>())
            .Returns(bucket);

        await _recorder.RecordAsync(
            ValidEvent(value: 30m, occurredAt: occurred), CancellationToken.None);

        bucket.Count.Should().Be(3);
        bucket.ValueSum.Should().Be(130m);
        bucket.ValueMin.Should().Be(30m);
        bucket.ValueMax.Should().Be(60m);
        bucket.LastEventAt.Should().Be(occurred);
        _metrics.Received(1).Update(bucket);
    }
}
