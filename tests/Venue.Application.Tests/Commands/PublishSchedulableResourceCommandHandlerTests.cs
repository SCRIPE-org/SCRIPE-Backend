using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Commands;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Commands;

using Entity = Venue.Domain.Entities.SchedulableResource;

public sealed class PublishSchedulableResourceCommandHandlerTests
{
    private readonly ISchedulableResourceRepository _repository =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly IFacilityResourceProfileReader _profileReader =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IAvailabilityCalendarRepository _calendars =
        Substitute.For<IAvailabilityCalendarRepository>();
    private readonly PublishSchedulableResourceCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public PublishSchedulableResourceCommandHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _calendars
            .HasAnyUsableActiveCalendarAsync(
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _handler = new PublishSchedulableResourceCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _profileReader,
            _currentUser,
            _l,
            _calendars,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    private Entity ReadyLeafResource(Guid id, Guid profileId) =>
        new()
        {
            Id = id,
            FacilityResourceProfileId = profileId,
            Name = "Court 1",
            IsComposite = false,
            UnitCount = 1,
            Capacity = new CapacityPolicy
            {
                AllocationMode = ResourceAllocationMode.SingleUnit,
                MaxConcurrentUsage = 1,
            },
            PublicationStatus = PublicationStatus.Draft,
        };

    [Fact]
    public async Task Handle_ShouldPublish_WhenEveryChecklistItemIsMet()
    {
        var id = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var entity = ReadyLeafResource(id, profileId);
        var command = new PublishSchedulableResourceCommand("encrypted-id");

        _idEncryption.TryDecrypt(command.Id).Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(entity);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Pitch 1",
                        true,
                        true,
                        1
                    )
                )
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        entity.PublicationStatus.Should().Be(PublicationStatus.Published);
        entity.PublishedAtUtc.Should().NotBeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldBeIdempotent_WhenAlreadyPublished()
    {
        var id = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var entity = ReadyLeafResource(id, profileId);
        entity.PublicationStatus = PublicationStatus.Published;
        var command = new PublishSchedulableResourceCommand("encrypted-id");

        _idEncryption.TryDecrypt(command.Id).Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(entity);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenProfileIsNotOperationallyReady()
    {
        var id = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var entity = ReadyLeafResource(id, profileId);
        var command = new PublishSchedulableResourceCommand("encrypted-id");

        _idEncryption.TryDecrypt(command.Id).Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(entity);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Pitch 1",
                        false,
                        true,
                        1
                    )
                )
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        entity.PublicationStatus.Should().Be(PublicationStatus.Draft);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenCompositeResourceHasNoChildren()
    {
        var id = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var entity = new Entity
        {
            Id = id,
            FacilityResourceProfileId = profileId,
            Name = "Court Complex",
            IsComposite = true,
        };
        var command = new PublishSchedulableResourceCommand("encrypted-id");

        _idEncryption.TryDecrypt(command.Id).Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(entity);
        _repository.HasChildrenAsync(id, Arg.Any<CancellationToken>()).Returns(false);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Pitch 1",
                        true,
                        true,
                        1
                    )
                )
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldPublishCompositeResource_WhenItHasAtLeastOneChild()
    {
        var id = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var entity = new Entity
        {
            Id = id,
            FacilityResourceProfileId = profileId,
            Name = "Court Complex",
            IsComposite = true,
        };
        var command = new PublishSchedulableResourceCommand("encrypted-id");

        _idEncryption.TryDecrypt(command.Id).Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(entity);
        _repository.HasChildrenAsync(id, Arg.Any<CancellationToken>()).Returns(true);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Pitch 1",
                        true,
                        true,
                        1
                    )
                )
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        entity.PublicationStatus.Should().Be(PublicationStatus.Published);
    }
}
