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

public sealed class UpdateSchedulableResourceCommandHandlerTests
{
    private readonly ISchedulableResourceRepository _repository =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdateSchedulableResourceCommandHandler _handler;

    public UpdateSchedulableResourceCommandHandlerTests()
    {
        _handler = new UpdateSchedulableResourceCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _l,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    private static UpdateSchedulableResourceCommand LeafCommand(
        string id = "encrypted-id",
        string? parentId = null
    ) =>
        new(
            id,
            "Updated Name",
            "Updated Description",
            parentId,
            false,
            "Court",
            1,
            ResourceAllocationMode.SingleUnit,
            1
        );

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        var command = LeafCommand();
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, Name = "Old Name" };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _repository
            .NameExistsAsync(command.Name, decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.Name.Should().Be(command.Name);
        existingEntity.Description.Should().Be(command.Description);
        existingEntity.Capacity!.MaxConcurrentUsage.Should().Be(1);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var command = LeafCommand("invalid-id");
        _idEncryption.TryDecrypt(command.Id).Returns(Guid.Empty);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var command = LeafCommand();
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenNameAlreadyExists()
    {
        var command = LeafCommand();
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, Name = "Old Name" };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _repository
            .NameExistsAsync(command.Name, decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectReparent_WhenProposedParentIsTheResourceItself()
    {
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, Name = "Court 1" };
        var command = LeafCommand(parentId: "encrypted-self-id");

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt("encrypted-self-id").Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _repository
            .GetAncestorIdsAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.CompositionCycle);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectReparent_WhenProposedParentsAncestorChainContainsTheResource()
    {
        var resourceId = Guid.NewGuid();
        var proposedParentId = Guid.NewGuid();
        var existingEntity = new Entity { Id = resourceId, Name = "Court 1" };
        var proposedParent = new Entity { Id = proposedParentId, IsComposite = true };
        var command = LeafCommand(parentId: "encrypted-parent-id");

        _idEncryption.TryDecrypt(command.Id).Returns(resourceId);
        _repository.GetByIdAsync(resourceId, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _idEncryption.TryDecrypt("encrypted-parent-id").Returns(proposedParentId);
        _repository
            .GetByIdAsync(proposedParentId, Arg.Any<CancellationToken>())
            .Returns(proposedParent);
        // proposedParent's own ancestor chain already contains resourceId (resourceId is an
        // ancestor of proposedParent) — assigning proposedParent as resourceId's parent would
        // close a loop.
        _repository
            .GetAncestorIdsAsync(proposedParentId, Arg.Any<CancellationToken>())
            .Returns([resourceId]);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.CompositionCycle);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowReparent_WhenProposedParentIsUnrelated()
    {
        var resourceId = Guid.NewGuid();
        var proposedParentId = Guid.NewGuid();
        var existingEntity = new Entity { Id = resourceId, Name = "Old Name" };
        var proposedParent = new Entity { Id = proposedParentId, IsComposite = true };
        var command = LeafCommand(parentId: "encrypted-parent-id");

        _idEncryption.TryDecrypt(command.Id).Returns(resourceId);
        _repository.GetByIdAsync(resourceId, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _idEncryption.TryDecrypt("encrypted-parent-id").Returns(proposedParentId);
        _repository
            .GetByIdAsync(proposedParentId, Arg.Any<CancellationToken>())
            .Returns(proposedParent);
        _repository
            .GetAncestorIdsAsync(proposedParentId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());
        _repository
            .NameExistsAsync(command.Name, resourceId, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.ParentSchedulableResourceId.Should().Be(proposedParentId);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenRowVersionIsStaleOrMismatched()
    {
        var originalToken = Guid.NewGuid().ToByteArray();
        var staleToken = Guid.NewGuid().ToByteArray();
        var command = LeafCommand() with { RowVersion = staleToken };
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Name = "Court 1",
            RowVersion = originalToken,
        };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _l["venue.concurrencyConflict"].Returns("Another user modified this entity.");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
