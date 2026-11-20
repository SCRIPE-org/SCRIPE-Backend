using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Commands;
using Venue.Application.DTOs;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Commands;

using Entity = Venue.Domain.Entities.AvailabilityCalendar;

public sealed class DefineAvailabilityCommandHandlerTests
{
    private readonly IAvailabilityCalendarRepository _calendarRepository =
        Substitute.For<IAvailabilityCalendarRepository>();
    private readonly ISchedulableResourceRepository _resourceRepository =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDistributedLock _distributedLock = Substitute.For<IDistributedLock>();
    private readonly DefineAvailabilityCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();

    public DefineAvailabilityCommandHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _idEncryption.TryDecrypt("encrypted-resource-id").Returns(_resourceId);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = _resourceId,
                    TenantId = _tenantId,
                    Name = "Court 1",
                    Capacity = new CapacityPolicy { MaxConcurrentUsage = 4 },
                }
            );
        _calendarRepository
            .HasOverlappingActiveCalendarAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-calendar-id");
        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");
        _distributedLock
            .AcquireAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Substitute.For<IAsyncDisposable>());

        _handler = new DefineAvailabilityCommandHandler(
            _calendarRepository,
            _resourceRepository,
            _unitOfWork,
            _idEncryption,
            _l,
            _currentUser,
            _distributedLock,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    private static AvailabilityWindowInput MondayWindow() =>
        new(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(17, 0), null);

    private DefineAvailabilityCommand ValidCommand(
        IReadOnlyList<AvailabilityWindowInput>? windows = null
    ) =>
        new(
            "encrypted-resource-id",
            "UTC",
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            null,
            windows ?? [MondayWindow()]
        );

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenDefinedSuccessfully()
    {
        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-calendar-id");
        await _calendarRepository
            .Received(1)
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailClosed_WhenEffectiveTenantIdIsNull()
    {
        _currentUser.EffectiveTenantId.Returns((Guid?)null);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _calendarRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenResourceDoesNotExist()
    {
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns((SchedulableResource?)null);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _calendarRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenTimeZoneIsInvalid()
    {
        var command = ValidCommand() with { TimeZoneId = "Not/A_Real_Zone" };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidTimezone);
        await _calendarRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenEffectiveToIsBeforeEffectiveFrom()
    {
        var command = ValidCommand() with
        {
            EffectiveFrom = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc),
            EffectiveTo = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _calendarRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenNoWindowsAreProvided()
    {
        var result = await _handler.Handle(ValidCommand(windows: []), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _calendarRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenAWindowStartIsNotBeforeItsEnd()
    {
        var badWindow = new AvailabilityWindowInput(
            DayOfWeek.Monday,
            new TimeOnly(17, 0),
            new TimeOnly(9, 0),
            null
        );

        var result = await _handler.Handle(
            ValidCommand(windows: [badWindow]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _calendarRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenTwoWindowsOverlapOnTheSameDay()
    {
        var first = new AvailabilityWindowInput(
            DayOfWeek.Monday,
            new TimeOnly(9, 0),
            new TimeOnly(13, 0),
            null
        );
        var overlapping = new AvailabilityWindowInput(
            DayOfWeek.Monday,
            new TimeOnly(12, 0),
            new TimeOnly(17, 0),
            null
        );

        var result = await _handler.Handle(
            ValidCommand(windows: [first, overlapping]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _calendarRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowTwoNonOverlappingWindows_OnTheSameDay()
    {
        var morning = new AvailabilityWindowInput(
            DayOfWeek.Monday,
            new TimeOnly(9, 0),
            new TimeOnly(12, 0),
            null
        );
        var evening = new AvailabilityWindowInput(
            DayOfWeek.Monday,
            new TimeOnly(14, 0),
            new TimeOnly(17, 0),
            null
        );

        var result = await _handler.Handle(
            ValidCommand(windows: [morning, evening]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenAnActiveCalendarAlreadyOverlaps()
    {
        _calendarRepository
            .HasOverlappingActiveCalendarAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _calendarRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampTenantAndActiveStatus_AndAttachWindows_WhenCreated()
    {
        Entity? captured = null;
        await _calendarRepository.AddAsync(
            Arg.Do<Entity>(e => captured = e),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.TenantId.Should().Be(_tenantId);
        captured.ResourceId.Should().Be(_resourceId);
        captured.Status.Should().Be(AvailabilityCalendarStatus.Active);
        captured.TimeZoneId.Should().Be("UTC");
        captured.Windows.Should().ContainSingle();
        captured.Windows.Single().DayOfWeek.Should().Be(DayOfWeek.Monday);
        captured.Windows.Single().TenantId.Should().Be(_tenantId);
        captured.Windows.Single().ResourceId.Should().Be(_resourceId);
    }

    [Fact]
    public async Task Handle_ShouldConvertLocalEffectiveDateToUtc_AndLockPerTenantResource()
    {
        Entity? captured = null;
        await _calendarRepository.AddAsync(
            Arg.Do<Entity>(e => captured = e),
            Arg.Any<CancellationToken>()
        );
        var command = ValidCommand() with
        {
            TimeZoneId = "Africa/Cairo",
            EffectiveFrom = new DateTime(2026, 9, 1),
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.EffectiveFrom.Should().Be(new DateTime(2026, 8, 31, 21, 0, 0, DateTimeKind.Utc));
        await _distributedLock
            .Received(1)
            .AcquireAsync(
                $"availability-calendar:{_tenantId}:{_resourceId}",
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldAcceptCairoEffectiveDate_WhenDstStartsAtLocalMidnight()
    {
        Entity? captured = null;
        await _calendarRepository.AddAsync(
            Arg.Do<Entity>(e => captured = e),
            Arg.Any<CancellationToken>()
        );
        var command = ValidCommand() with
        {
            TimeZoneId = "Africa/Cairo",
            EffectiveFrom = new DateTime(2026, 4, 24),
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.EffectiveFrom.Should().Be(new DateTime(2026, 4, 23, 22, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Handle_ShouldReturnConcurrencyConflict_WhenResourceCalendarLockTimesOut()
    {
        _distributedLock
            .AcquireAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns<IAsyncDisposable>(_ => throw new TimeoutException());

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await _calendarRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldNormalizeMidnightClosing_WhenEndIs0000AndStartIsGreaterThan0000()
    {
        Entity? captured = null;
        await _calendarRepository.AddAsync(
            Arg.Do<Entity>(e => captured = e),
            Arg.Any<CancellationToken>()
        );
        var midnightWindow = new AvailabilityWindowInput(
            DayOfWeek.Monday,
            new TimeOnly(8, 0),
            new TimeOnly(0, 0),
            null
        );

        var result = await _handler.Handle(
            ValidCommand(windows: [midnightWindow]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.Windows.Should().HaveCount(1);
        captured.Windows.First().EndLocal.Should().Be(new TimeOnly(23, 59, 59));
    }

    [Fact]
    public async Task Handle_ShouldRejectMidnightWindow_WhenBothStartAndEndAre0000()
    {
        var zeroWindow = new AvailabilityWindowInput(
            DayOfWeek.Monday,
            new TimeOnly(0, 0),
            new TimeOnly(0, 0),
            null
        );

        var result = await _handler.Handle(
            ValidCommand(windows: [zeroWindow]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
    }
}
