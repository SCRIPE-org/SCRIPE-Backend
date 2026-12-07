using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Commands;
using Venue.Application.DTOs;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Commands;

public sealed class ReplaceAvailabilityCalendarCommandHandlerTests
{
    private readonly IAvailabilityCalendarRepository _calendars =
        Substitute.For<IAvailabilityCalendarRepository>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDistributedLock _lock = Substitute.For<IDistributedLock>();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly Guid _calendarId = Guid.NewGuid();
    private const long Version = 7;
    private readonly ReplaceAvailabilityCalendarCommandHandler _handler;

    public ReplaceAvailabilityCalendarCommandHandlerTests()
    {
        _unitOfWork.ConfigureExecuteInTransaction<Result>();
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _ids.TryDecrypt("calendar-id").Returns(_calendarId);
        _lock
            .AcquireAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Substitute.For<IAsyncDisposable>());
        _resources
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = _resourceId,
                    TenantId = _tenantId,
                    Name = "Court",
                    Capacity = new CapacityPolicy { MaxConcurrentUsage = 4 },
                }
            );
        _calendars
            .HasOverlappingActiveCalendarAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime?>(),
                _calendarId,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _calendars
            .TryAdvanceVersionAsync(_calendarId, Version, Arg.Any<CancellationToken>())
            .Returns(1);
        _l[Arg.Any<string>()].Returns("localized");

        _handler = new ReplaceAvailabilityCalendarCommandHandler(
            _calendars,
            _resources,
            _unitOfWork,
            _ids,
            _l,
            _currentUser,
            _lock,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    private AvailabilityCalendar Calendar() =>
        new()
        {
            Id = _calendarId,
            TenantId = _tenantId,
            ResourceId = _resourceId,
            TimeZoneId = "UTC",
            EffectiveFrom = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            Status = AvailabilityCalendarStatus.Active,
            Version = Version + 1,
            Windows =
            [
                new AvailabilityWindow
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    ResourceId = _resourceId,
                    AvailabilityCalendarId = _calendarId,
                    DayOfWeek = DayOfWeek.Monday,
                    StartLocal = new TimeOnly(8, 0),
                    EndLocal = new TimeOnly(12, 0),
                },
            ],
        };

    private ReplaceAvailabilityCalendarCommand Command(long expected = Version) =>
        new(
            "calendar-id",
            "UTC",
            new DateTime(2026, 9, 1),
            null,
            [
                new AvailabilityWindowInput(
                    DayOfWeek.Tuesday,
                    new TimeOnly(10, 0),
                    new TimeOnly(18, 0),
                    3
                ),
            ],
            expected
        );

    [Fact]
    public async Task Handle_ShouldReplaceCompleteWeeklyPattern_InOnePass()
    {
        var snapshot = Calendar();
        var tracked = Calendar();
        _calendars
            .GetByIdWithWindowsAsync(_calendarId, Arg.Any<CancellationToken>())
            .Returns(snapshot);
        _calendars
            .GetByIdWithWindowsForUpdateAsync(_calendarId, Arg.Any<CancellationToken>())
            .Returns(tracked);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        tracked.Windows.Should().ContainSingle();
        tracked.Windows.Single().DayOfWeek.Should().Be(DayOfWeek.Tuesday);
        tracked.Windows.Single().CapacityOverride.Should().Be(3);
        await _unitOfWork.Received(1).BeginTransactionAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _lock
            .Received(1)
            .AcquireAsync(
                $"availability-calendar:{_tenantId}:{_resourceId}",
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldRejectStaleEditorWithoutSaving()
    {
        var calendar = Calendar();
        _calendars
            .GetByIdWithWindowsAsync(_calendarId, Arg.Any<CancellationToken>())
            .Returns(calendar);
        _calendars
            .TryAdvanceVersionAsync(_calendarId, Version - 1, Arg.Any<CancellationToken>())
            .Returns(0);

        var result = await _handler.Handle(Command(Version - 1), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await _unitOfWork.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenCalendarIsOutsideTenantScope()
    {
        _calendars
            .GetByIdWithWindowsAsync(_calendarId, Arg.Any<CancellationToken>())
            .Returns((AvailabilityCalendar?)null);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldRejectCapacityOverrideAboveResourceMaximum()
    {
        var calendar = Calendar();
        _calendars
            .GetByIdWithWindowsAsync(_calendarId, Arg.Any<CancellationToken>())
            .Returns(calendar);
        _calendars
            .GetByIdWithWindowsForUpdateAsync(_calendarId, Arg.Any<CancellationToken>())
            .Returns(calendar);
        var command = Command() with
        {
            Windows =
            [
                new AvailabilityWindowInput(
                    DayOfWeek.Monday,
                    new TimeOnly(9, 0),
                    new TimeOnly(10, 0),
                    5
                ),
            ],
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConcurrencyConflict_WhenResourceCalendarLockTimesOut()
    {
        var snapshot = Calendar();
        _calendars
            .GetByIdWithWindowsAsync(_calendarId, Arg.Any<CancellationToken>())
            .Returns(snapshot);
        _lock
            .AcquireAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns<IAsyncDisposable>(_ => throw new TimeoutException());

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await _calendars
            .DidNotReceive()
            .TryAdvanceVersionAsync(Arg.Any<Guid>(), Arg.Any<long>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConcurrencyConflict_WhenRowVersionMismatchesSnapshot()
    {
        var snapshot = Calendar();
        snapshot.RowVersion = [1, 2, 3, 4];
        _calendars
            .GetByIdWithWindowsAsync(_calendarId, Arg.Any<CancellationToken>())
            .Returns(snapshot);

        var result = await _handler.Handle(
            Command() with
            {
                RowVersion = [9, 9, 9, 9],
            },
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await _calendars
            .DidNotReceive()
            .TryAdvanceVersionAsync(Arg.Any<Guid>(), Arg.Any<long>(), Arg.Any<CancellationToken>());
    }
}
