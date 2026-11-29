using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Commands;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Commands;

using Entity = Venue.Domain.Entities.AvailabilityException;

public sealed class CreateAvailabilityExceptionCommandHandlerTests
{
    private readonly ISchedulableResourceRepository _resourceRepository =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IAvailabilityExceptionRepository _exceptionRepository =
        Substitute.For<IAvailabilityExceptionRepository>();
    private readonly IBlackoutRepository _blackoutRepository =
        Substitute.For<IBlackoutRepository>();
    private readonly IMaintenanceBlockRepository _maintenanceRepository =
        Substitute.For<IMaintenanceBlockRepository>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreateAvailabilityExceptionCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();

    public CreateAvailabilityExceptionCommandHandlerTests()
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
                }
            );
        _blackoutRepository
            .GetOverlappingAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<Blackout>());
        _maintenanceRepository
            .GetOverlappingAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<MaintenanceBlock>());
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-exception-id");
        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");

        _handler = new CreateAvailabilityExceptionCommandHandler(
            _resourceRepository,
            _exceptionRepository,
            _blackoutRepository,
            _maintenanceRepository,
            _unitOfWork,
            _idEncryption,
            _l,
            _currentUser,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    private CreateAvailabilityExceptionCommand OpenCommand() =>
        new(
            "encrypted-resource-id",
            "UTC",
            new DateTime(2026, 8, 10, 14, 0, 0, DateTimeKind.Unspecified),
            new DateTime(2026, 8, 10, 16, 0, 0, DateTimeKind.Unspecified),
            AvailabilityExceptionMode.Open,
            "One-off community event",
            0
        );

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenCreatedSuccessfully()
    {
        var result = await _handler.Handle(OpenCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-exception-id");
        await _exceptionRepository
            .Received(1)
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailClosed_WhenEffectiveTenantIdIsNull()
    {
        _currentUser.EffectiveTenantId.Returns((Guid?)null);

        var result = await _handler.Handle(OpenCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _exceptionRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenResourceDoesNotExist()
    {
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns((SchedulableResource?)null);

        var result = await _handler.Handle(OpenCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _exceptionRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenReasonIsBlank()
    {
        var command = OpenCommand() with { Reason = "   " };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
        await _exceptionRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenTimeZoneIsInvalid()
    {
        var command = OpenCommand() with { TimeZoneId = "Not/A_Real_Zone" };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidTimezone);
        await _exceptionRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    /// <summary>US DST spring-forward 2026: clocks jump from 02:00 to 03:00 on March 8 — 02:30 does not exist.</summary>
    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenLocalStartDoesNotExist_DueToDstSpringForward()
    {
        var command = OpenCommand() with
        {
            TimeZoneId = "America/New_York",
            StartLocal = new DateTime(2026, 3, 8, 2, 30, 0, DateTimeKind.Unspecified),
            EndLocal = new DateTime(2026, 3, 8, 4, 0, 0, DateTimeKind.Unspecified),
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NonexistentLocalTime);
        await _exceptionRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenStartIsNotBeforeEnd()
    {
        var command = OpenCommand() with
        {
            StartLocal = new DateTime(2026, 8, 10, 16, 0, 0, DateTimeKind.Unspecified),
            EndLocal = new DateTime(2026, 8, 10, 14, 0, 0, DateTimeKind.Unspecified),
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _exceptionRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Architecture Map §7: an opening exception cannot override a hard safety closure.</summary>
    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenAHardBlockBlackoutOverlapsAnOpeningException()
    {
        _blackoutRepository
            .GetOverlappingAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<Blackout>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        ResourceId = _resourceId,
                        TenantId = _tenantId,
                        HardBlock = true,
                        Reason = "structural closure",
                        StartUtc = new DateTime(2026, 8, 10, 0, 0, 0, DateTimeKind.Utc),
                        EndUtc = new DateTime(2026, 8, 11, 0, 0, 0, DateTimeKind.Utc),
                        TimeZoneId = "UTC",
                    },
                }
            );

        var result = await _handler.Handle(OpenCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _exceptionRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenAHardBlockMaintenanceBlockOverlapsAnOpeningException()
    {
        _maintenanceRepository
            .GetOverlappingAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<MaintenanceBlock>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        ResourceId = _resourceId,
                        TenantId = _tenantId,
                        HardBlock = true,
                        Reason = "resurfacing",
                        StartUtc = new DateTime(2026, 8, 10, 0, 0, 0, DateTimeKind.Utc),
                        EndUtc = new DateTime(2026, 8, 11, 0, 0, 0, DateTimeKind.Utc),
                        TimeZoneId = "UTC",
                    },
                }
            );

        var result = await _handler.Handle(OpenCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _exceptionRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowAnOpeningException_WhenOnlyASoftBlackoutOverlaps()
    {
        _blackoutRepository
            .GetOverlappingAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<Blackout>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        ResourceId = _resourceId,
                        TenantId = _tenantId,
                        HardBlock = false,
                        Reason = "operator preference",
                        StartUtc = new DateTime(2026, 8, 10, 0, 0, 0, DateTimeKind.Utc),
                        EndUtc = new DateTime(2026, 8, 11, 0, 0, 0, DateTimeKind.Utc),
                        TimeZoneId = "UTC",
                    },
                }
            );

        var result = await _handler.Handle(OpenCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _exceptionRepository
            .Received(1)
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowAClosingException_EvenWhenAHardBlockOverlaps()
    {
        _blackoutRepository
            .GetOverlappingAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<Blackout>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        ResourceId = _resourceId,
                        TenantId = _tenantId,
                        HardBlock = true,
                        Reason = "structural closure",
                        StartUtc = new DateTime(2026, 8, 10, 0, 0, 0, DateTimeKind.Utc),
                        EndUtc = new DateTime(2026, 8, 11, 0, 0, 0, DateTimeKind.Utc),
                        TimeZoneId = "UTC",
                    },
                }
            );
        var command = OpenCommand() with { Mode = AvailabilityExceptionMode.Closed };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldNotQueryBlocksAtAll_ForAClosingException()
    {
        var command = OpenCommand() with { Mode = AvailabilityExceptionMode.Closed };

        await _handler.Handle(command, CancellationToken.None);

        await _blackoutRepository
            .DidNotReceive()
            .GetOverlappingAsync(
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await _maintenanceRepository
            .DidNotReceive()
            .GetOverlappingAsync(
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldStampTenantAndManualSource_WhenCreated()
    {
        Entity? captured = null;
        await _exceptionRepository.AddAsync(
            Arg.Do<Entity>(e => captured = e),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(OpenCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.TenantId.Should().Be(_tenantId);
        captured.ResourceId.Should().Be(_resourceId);
        captured.Source.Should().Be(AvailabilityExceptionSource.Manual);
        captured.Mode.Should().Be(AvailabilityExceptionMode.Open);
        captured.Reason.Should().Be("One-off community event");
        captured.StartUtc.Kind.Should().Be(DateTimeKind.Utc);
        captured.EndUtc.Kind.Should().Be(DateTimeKind.Utc);
    }
}
