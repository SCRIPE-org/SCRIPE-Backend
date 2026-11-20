using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Commands;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Commands;

using Entity = Venue.Domain.Entities.Facility;
using VenueEntity = Venue.Domain.Entities.VenueProfile;

public sealed class CreateFacilityCommandHandlerTests
{
    private readonly IFacilityRepository _repository = Substitute.For<IFacilityRepository>();
    private readonly IVenueProfileRepository _venueProfileRepository =
        Substitute.For<IVenueProfileRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDistributedLock _distributedLock = Substitute.For<IDistributedLock>();
    private readonly CreateFacilityCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _venueProfileId = Guid.NewGuid();

    public CreateFacilityCommandHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _idEncryption.TryDecrypt("encrypted-venue-id").Returns(_venueProfileId);
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns(
                new VenueEntity
                {
                    Id = _venueProfileId,
                    TenantId = _tenantId,
                    IsActive = true,
                }
            );
        // Unlimited by default; individual tests override to exercise the quota boundary.
        _featureChecker
            .GetLimitAsync(_tenantId, "Venue.MaxFacilities", Arg.Any<CancellationToken>())
            .Returns(-1);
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
        _handler = new CreateFacilityCommandHandler(
            _repository,
            _venueProfileRepository,
            _idEncryption,
            _unitOfWork,
            _featureChecker,
            _l,
            _currentUser,
            _distributedLock,
            FacilityOperationalScopeGuardTestDouble.Allow()
        );
    }

    private static CreateFacilityCommand ValidCommand(
        string venueProfileId = "encrypted-venue-id"
    ) => new(venueProfileId, "BLD-A", "Building A", "Description");

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        var command = ValidCommand();
        _repository
            .CodeExistsAsync(_venueProfileId, command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampTenantAndVenue_OnTheCreatedEntity()
    {
        var command = ValidCommand();
        _repository
            .CodeExistsAsync(_venueProfileId, command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        await _handler.Handle(command, CancellationToken.None);

        captured!.TenantId.Should().Be(_tenantId);
        captured.VenueProfileId.Should().Be(_venueProfileId);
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
    public async Task Handle_ShouldReturnNotFound_WhenVenueProfileBelongsToAnotherTenant()
    {
        // The global tenant query filter already makes a foreign-tenant venue invisible to
        // GetByIdAsync, so "not found" and "belongs to another tenant" collapse identically.
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns((VenueEntity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnQuotaExceeded_WhenFacilityCountReachesTheLimit()
    {
        _featureChecker
            .GetLimitAsync(_tenantId, "Venue.MaxFacilities", Arg.Any<CancellationToken>())
            .Returns(2);
        _repository.CountForTenantAsync(Arg.Any<CancellationToken>()).Returns(2);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSucceed_WhenFacilityCountIsBelowTheLimit()
    {
        _featureChecker
            .GetLimitAsync(_tenantId, "Venue.MaxFacilities", Arg.Any<CancellationToken>())
            .Returns(2);
        _repository.CountForTenantAsync(Arg.Any<CancellationToken>()).Returns(1);
        _repository
            .CodeExistsAsync(_venueProfileId, Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenCodeAlreadyExistsWithinTheVenue()
    {
        var command = ValidCommand();
        _repository
            .CodeExistsAsync(_venueProfileId, command.Code, null, Arg.Any<CancellationToken>())
            .Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// The quota check-then-insert was a TOCTOU race: two concurrent requests could both read
    /// a count under the limit before either committed, silently exceeding Venue.MaxFacilities.
    /// A per-tenant distributed lock now serializes the whole check-then-insert section.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldAcquireAPerTenantLock_BeforeCheckingQuota()
    {
        _repository
            .CodeExistsAsync(_venueProfileId, Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(false);

        await _handler.Handle(ValidCommand(), CancellationToken.None);

        await _distributedLock
            .Received(1)
            .AcquireAsync(
                $"facility-quota:{_tenantId}",
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenTheQuotaLockCannotBeAcquired()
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
        await _repository.DidNotReceive().CountForTenantAsync(Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }
}
