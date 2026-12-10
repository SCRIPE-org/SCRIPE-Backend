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

using Entity = Venue.Domain.Entities.FacilityResourceProfile;
using FacilityEntity = Venue.Domain.Entities.Facility;

public sealed class CreateFacilityResourceProfileCommandHandlerTests
{
    private readonly IFacilityResourceProfileRepository _repository =
        Substitute.For<IFacilityResourceProfileRepository>();
    private readonly IFacilityRepository _facilityRepository =
        Substitute.For<IFacilityRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDistributedLock _distributedLock = Substitute.For<IDistributedLock>();
    private readonly CreateFacilityResourceProfileCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _facilityId = Guid.NewGuid();

    public CreateFacilityResourceProfileCommandHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _idEncryption.TryDecrypt("encrypted-facility-id").Returns(_facilityId);
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns(new FacilityEntity { Id = _facilityId, TenantId = _tenantId });
        // Lock always granted by default; the dedicated concurrency test below overrides this
        // to exercise the "another request is already inside the critical section" path.
        _distributedLock
            .AcquireAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Substitute.For<IAsyncDisposable>());
        _handler = new CreateFacilityResourceProfileCommandHandler(
            _repository,
            _facilityRepository,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _distributedLock,
            FacilityOperationalScopeGuardTestDouble.Allow()
        );
    }

    private static CreateFacilityResourceProfileCommand ValidCommand(
        string facilityId = "encrypted-facility-id",
        string? timeZoneId = null,
        IReadOnlyList<UsageTypeInput>? usageTypes = null
    ) =>
        new(
            facilityId,
            "PITCH-1",
            "Pitch 1",
            "Description",
            "Pitch",
            timeZoneId,
            timeZoneId is null ? OperatingDays.None : OperatingDays.All,
            timeZoneId is null ? null : new TimeOnly(9, 0),
            timeZoneId is null ? null : new TimeOnly(22, 0),
            10,
            10,
            usageTypes ?? Array.Empty<UsageTypeInput>()
        );

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        var command = ValidCommand();
        _repository
            .CodeExistsAsync(_facilityId, command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailClosed_WhenEffectiveTenantIdIsNull()
    {
        _currentUser.EffectiveTenantId.Returns((Guid?)null);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenFacilityBelongsToAnotherTenant()
    {
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns((FacilityEntity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenCodeAlreadyExistsWithinTheFacility()
    {
        var command = ValidCommand();
        _repository
            .CodeExistsAsync(_facilityId, command.Code, null, Arg.Any<CancellationToken>())
            .Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectInvalidTimezone()
    {
        var command = ValidCommand(timeZoneId: "Not/A_Real_Zone");
        _repository
            .CodeExistsAsync(_facilityId, command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidTimezone);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStoreOperatingPolicyAndUsageTypes_WhenProvided()
    {
        var usageTypes = new[] { new UsageTypeInput("football-5aside", "5-a-side Football") };
        var command = ValidCommand(timeZoneId: "Africa/Cairo", usageTypes: usageTypes);
        _repository
            .CodeExistsAsync(_facilityId, command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.OperatingPolicy.Should().NotBeNull();
        captured.OperatingPolicy!.TimeZoneId.Should().Be("Africa/Cairo");
        captured.UsageTypes.Should().ContainSingle(u => u.Code == "football-5aside");
    }

    [Fact]
    public async Task Handle_ShouldDefaultToCanonicalStandardUsageType_WhenNoUsageTypesProvided()
    {
        var command = ValidCommand(timeZoneId: "Africa/Cairo", usageTypes: null);
        _repository
            .CodeExistsAsync(_facilityId, command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!
            .UsageTypes.Should()
            .ContainSingle(u => u.Code == "STANDARD" && u.Label == "Standard Booking");
    }

    [Fact]
    public async Task Handle_ShouldRejectUsageTypeCodeExceedingColumnLength()
    {
        // Defense in depth: the owned-collection column is nvarchar(50); a caller reaching the
        // command directly (bypassing ASP.NET's [MaxLength] model binding) must still be
        // rejected with a clean validation error, never a raw SQL truncation exception.
        var usageTypes = new[] { new UsageTypeInput(new string('a', 51), "Label") };
        var command = ValidCommand(usageTypes: usageTypes);
        _repository
            .CodeExistsAsync(_facilityId, command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.MaxLength);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectTooManyUsageTypes()
    {
        var usageTypes = Enumerable
            .Range(0, 51)
            .Select(i => new UsageTypeInput($"code-{i}", $"Label {i}"))
            .ToArray();
        var command = ValidCommand(usageTypes: usageTypes);
        _repository
            .CodeExistsAsync(_facilityId, command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectDuplicateUsageTypeCodes()
    {
        var usageTypes = new[]
        {
            new UsageTypeInput("football-5aside", "5-a-side"),
            new UsageTypeInput("football-5aside", "Duplicate"),
        };
        var command = ValidCommand(usageTypes: usageTypes);
        _repository
            .CodeExistsAsync(_facilityId, command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Unique);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// True-concurrent duplicate-Code creation used to be an uncaught-500 path: two simultaneous
    /// requests could both pass CodeExistsAsync before either committed, then race at the DB's
    /// (FacilityId, Code) unique index. A per-facility distributed lock now serializes the whole
    /// check-then-insert section, mirroring CreateFacilityCommandHandler.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldAcquireAPerFacilityLock_BeforeCheckingCodeUniqueness()
    {
        var command = ValidCommand();
        _repository
            .CodeExistsAsync(_facilityId, command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);

        await _handler.Handle(command, CancellationToken.None);

        await _distributedLock
            .Received(1)
            .AcquireAsync(
                $"facility-resource-profile-code:{_facilityId}",
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenTheCodeLockCannotBeAcquired()
    {
        _distributedLock
            .AcquireAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns<IAsyncDisposable>(_ => throw new TimeoutException());
        _l[Arg.Any<string>()].Returns("Busy, try again.");

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await _repository
            .DidNotReceive()
            .CodeExistsAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldNormalizeMidnightClosing_WhenClosesAtIs0000()
    {
        var command = ValidCommand(timeZoneId: "Africa/Cairo") with
        {
            OpensAt = new TimeOnly(8, 0),
            ClosesAt = new TimeOnly(0, 0),
        };
        _repository
            .CodeExistsAsync(_facilityId, command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.OperatingPolicy.Should().NotBeNull();
        captured.OperatingPolicy!.OpensAt.Should().Be(new TimeOnly(8, 0));
        captured.OperatingPolicy!.ClosesAt.Should().Be(new TimeOnly(23, 59, 59));
    }
}
