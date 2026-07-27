using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using NSubstitute;
using ResourceSchedulingBooking.Application.Commands;
using ResourceSchedulingBooking.Domain.Entities;
using ResourceSchedulingBooking.Domain.Interfaces;
using ResourceSchedulingBooking.Application.Abstractions;

namespace ResourceSchedulingBooking.Application.Tests.Commands;

using Entity = ResourceSchedulingBooking.Domain.Entities.SchedulableResource;

public sealed class CreateSchedulableResourceCommandHandlerTests
{
    private readonly ISchedulableResourceRepository _repository = Substitute.For<ISchedulableResourceRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IResourceSchedulingBookingUnitOfWork _unitOfWork = Substitute.For<IResourceSchedulingBookingUnitOfWork>();
    private readonly IFacilityResourceProfileReader _profileReader = Substitute.For<IFacilityResourceProfileReader>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreateSchedulableResourceCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _profileId = Guid.NewGuid();

    public CreateSchedulableResourceCommandHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _idEncryption.TryDecrypt("encrypted-profile-id").Returns(_profileId);
        _profileReader.GetByIdAsync(_tenantId, _profileId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new FacilityResourceProfileSummary(_profileId, _tenantId, "Pitch 1", true, true, 1)));
        _featureChecker.GetLimitAsync(_tenantId, "Venue.MaxBookableResources", Arg.Any<CancellationToken>()).Returns(-1);
        _handler = new CreateSchedulableResourceCommandHandler(
            _repository, _idEncryption, _unitOfWork, _profileReader, _featureChecker, _l, _currentUser);
    }

    private static CreateSchedulableResourceCommand LeafCommand(
        string profileId = "encrypted-profile-id", string? parentId = null) =>
        new(profileId, "Court 1", "Description", parentId, false, "Court", 1, ResourceAllocationMode.SingleUnit, 1);

    private static CreateSchedulableResourceCommand CompositeCommand(string profileId = "encrypted-profile-id") =>
        new(profileId, "Court Complex", "Description", null, true, null, 0, ResourceAllocationMode.SingleUnit, 0);

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        var command = LeafCommand();
        _repository.NameExistsAsync(command.Name, null, Arg.Any<CancellationToken>()).Returns(false);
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

        var result = await _handler.Handle(LeafCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldPropagateNotFound_WhenProfileBelongsToAnotherTenant()
    {
        var notFound = Error.NotFound(ErrorCodes.NotFound, "Profile not found.");
        _profileReader.GetByIdAsync(_tenantId, _profileId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<FacilityResourceProfileSummary>(notFound));

        var result = await _handler.Handle(LeafCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Be(notFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnQuotaExceeded_WhenResourceCountReachesTheLimit()
    {
        _featureChecker.GetLimitAsync(_tenantId, "Venue.MaxBookableResources", Arg.Any<CancellationToken>()).Returns(5);
        _repository.CountForTenantAsync(Arg.Any<CancellationToken>()).Returns(5);

        var result = await _handler.Handle(LeafCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenNameAlreadyExists()
    {
        var command = LeafCommand();
        _repository.NameExistsAsync(command.Name, null, Arg.Any<CancellationToken>()).Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectLeafResource_WithInvalidCapacity()
    {
        var command = LeafCommand() with { MaxConcurrentUsage = 0 };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldPersistCapacityPolicy_ForALeafResource()
    {
        var command = LeafCommand();
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.Capacity.Should().NotBeNull();
        captured.Capacity!.MaxConcurrentUsage.Should().Be(1);
        captured.IsComposite.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShouldNeverPersistCapacityPolicy_ForACompositeResource()
    {
        var command = CompositeCommand();
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.Capacity.Should().BeNull();
        captured.IsComposite.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenParentResourceDoesNotExist()
    {
        var parentId = Guid.NewGuid();
        _idEncryption.TryDecrypt("encrypted-parent-id").Returns(parentId);
        _repository.GetByIdAsync(parentId, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(LeafCommand(parentId: "encrypted-parent-id"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampTenant_AndAssignTheParent_WhenOneIsProvided()
    {
        var parentId = Guid.NewGuid();
        _idEncryption.TryDecrypt("encrypted-parent-id").Returns(parentId);
        _repository.GetByIdAsync(parentId, Arg.Any<CancellationToken>())
            .Returns(new Entity { Id = parentId, TenantId = _tenantId, IsComposite = true });
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(LeafCommand(parentId: "encrypted-parent-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.TenantId.Should().Be(_tenantId);
        captured.ParentSchedulableResourceId.Should().Be(parentId);
    }
}
