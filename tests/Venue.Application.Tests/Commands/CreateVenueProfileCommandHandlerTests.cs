using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Commands;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Commands;

using Entity = Venue.Domain.Entities.VenueProfile;

public sealed class CreateVenueProfileCommandHandlerTests
{
    private readonly IVenueProfileRepository _repository =
        Substitute.For<IVenueProfileRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly ISiteReader _siteReader = Substitute.For<ISiteReader>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDistributedLock _distributedLock = Substitute.For<IDistributedLock>();
    private readonly CreateVenueProfileCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _siteId = Guid.NewGuid();

    public CreateVenueProfileCommandHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _idEncryption.TryDecrypt("encrypted-site-id").Returns(_siteId);
        _siteReader
            .GetByIdAsync(_tenantId, _siteId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(new SiteSummary(_siteId, _tenantId, "Main Site", "Africa/Cairo"))
            );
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
        _handler = new CreateVenueProfileCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _siteReader,
            _l,
            _currentUser,
            _distributedLock,
            FacilityOperationalScopeGuardTestDouble.Allow()
        );
    }

    private static CreateVenueProfileCommand ValidCommand(string siteId = "encrypted-site-id") =>
        new(siteId, "MAIN", "Main Venue", "Description");

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        var command = ValidCommand();
        _repository
            .CodeExistsAsync(command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);
        _repository
            .NameExistsAsync(command.Name, null, Arg.Any<CancellationToken>())
            .Returns(false);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampTenantAndSite_OnTheCreatedEntity()
    {
        var command = ValidCommand();
        _repository
            .CodeExistsAsync(command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);
        _repository
            .NameExistsAsync(command.Name, null, Arg.Any<CancellationToken>())
            .Returns(false);
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        await _handler.Handle(command, CancellationToken.None);

        captured!.TenantId.Should().Be(_tenantId);
        captured.SiteId.Should().Be(_siteId);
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
    public async Task Handle_ShouldFail_WhenSiteIdIsNotDecryptable()
    {
        _idEncryption.TryDecrypt("garbage").Returns((Guid?)null);

        var result = await _handler.Handle(ValidCommand("garbage"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldPropagateNotFound_WhenSiteBelongsToAnotherTenant()
    {
        // The reader itself is fail-closed and enumeration-safe (Slice 0, D-25) — a foreign
        // site returns the identical NotFound as a non-existent one. This handler must simply
        // propagate that, never substitute its own more-permissive check.
        var notFound = Error.NotFound(ErrorCodes.NotFound, "Site not found.");
        _siteReader
            .GetByIdAsync(_tenantId, _siteId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<SiteSummary>(notFound));

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Be(notFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenCodeAlreadyExists()
    {
        var command = ValidCommand();
        _repository.CodeExistsAsync(command.Code, null, Arg.Any<CancellationToken>()).Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenNameAlreadyExists()
    {
        var command = ValidCommand();
        _repository
            .CodeExistsAsync(command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);
        _repository.NameExistsAsync(command.Name, null, Arg.Any<CancellationToken>()).Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// True-concurrent duplicate Code/Name creation used to be an uncaught-500 path: two
    /// simultaneous requests could both pass CodeExistsAsync/NameExistsAsync before either
    /// committed, then race at the DB's unique index. A per-tenant distributed lock now
    /// serializes the whole check-then-insert section, mirroring CreateFacilityCommandHandler.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldAcquireAPerTenantLock_BeforeCheckingCodeAndNameUniqueness()
    {
        var command = ValidCommand();
        _repository
            .CodeExistsAsync(command.Code, null, Arg.Any<CancellationToken>())
            .Returns(false);
        _repository
            .NameExistsAsync(command.Name, null, Arg.Any<CancellationToken>())
            .Returns(false);

        await _handler.Handle(command, CancellationToken.None);

        await _distributedLock
            .Received(1)
            .AcquireAsync(
                $"venue-profile-code:{_tenantId}",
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
            .CodeExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }
}
