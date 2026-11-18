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

public sealed class UpdateFacilityCommandHandlerTests
{
    private readonly IFacilityRepository _repository = Substitute.For<IFacilityRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdateFacilityCommandHandler _handler;

    public UpdateFacilityCommandHandlerTests()
    {
        _handler = new UpdateFacilityCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _l,
            FacilityOperationalScopeGuardTestDouble.Allow()
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        var token = Guid.NewGuid().ToByteArray();
        var command = new UpdateFacilityCommand(
            "encrypted-id",
            "BLD-B",
            "Updated Name",
            "Updated Description"
        )
        {
            RowVersion = token,
        };
        var decryptedGuid = Guid.NewGuid();
        var venueProfileId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            VenueProfileId = venueProfileId,
            Name = "Old Name",
            Code = "BLD-A",
            RowVersion = token,
        };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _repository
            .CodeExistsAsync(
                venueProfileId,
                command.Code,
                decryptedGuid,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.Code.Should().Be(command.Code);
        existingEntity.Name.Should().Be(command.Name);
        existingEntity.Description.Should().Be(command.Description);
        // VenueProfileId must never be reassigned by an update.
        existingEntity.VenueProfileId.Should().Be(venueProfileId);

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenCodeAlreadyExistsWithinTheVenue()
    {
        var token = Guid.NewGuid().ToByteArray();
        var command = new UpdateFacilityCommand(
            "encrypted-id",
            "DUP",
            "Updated Name",
            "Updated Description"
        )
        {
            RowVersion = token,
        };
        var decryptedGuid = Guid.NewGuid();
        var venueProfileId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            VenueProfileId = venueProfileId,
            Code = "OLD",
            RowVersion = token,
        };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _repository
            .CodeExistsAsync(
                venueProfileId,
                command.Code,
                decryptedGuid,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var command = new UpdateFacilityCommand(
            "invalid-id",
            "BLD-A",
            "Updated Name",
            "Updated Description"
        );
        _idEncryption.TryDecrypt(command.Id).Returns(Guid.Empty);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var command = new UpdateFacilityCommand(
            "encrypted-id",
            "BLD-A",
            "Updated Name",
            "Updated Description"
        );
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
    public async Task Handle_ShouldNotMutate_WhenTheCurrentOperatorIsOutsideTheOperationalScope()
    {
        var command = new UpdateFacilityCommand(
            "encrypted-id",
            "BLD-B",
            "Updated Name",
            "Updated Description"
        );
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            TenantId = Guid.NewGuid(),
            Code = "BLD-A",
            Name = "Old",
        };
        var deniedHandler = new UpdateFacilityCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _l,
            FacilityOperationalScopeGuardTestDouble.Deny()
        );

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        var result = await deniedHandler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existingEntity.Code.Should().Be("BLD-A");
        await _repository
            .DidNotReceive()
            .CodeExistsAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenRowVersionIsMissingButEntityHasRowVersion()
    {
        var originalToken = Guid.NewGuid().ToByteArray();
        var command = new UpdateFacilityCommand(
            "encrypted-id",
            "BLD-B",
            "Updated Name",
            "Updated Description"
        )
        {
            RowVersion = null,
        };
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            VenueProfileId = Guid.NewGuid(),
            Code = "BLD-A",
            Name = "Old",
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

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenRowVersionIsStaleOrMismatched()
    {
        var originalToken = Guid.NewGuid().ToByteArray();
        var staleToken = Guid.NewGuid().ToByteArray();
        var command = new UpdateFacilityCommand(
            "encrypted-id",
            "BLD-B",
            "Updated Name",
            "Updated Description"
        )
        {
            RowVersion = staleToken,
        };
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            VenueProfileId = Guid.NewGuid(),
            Code = "BLD-A",
            Name = "Old",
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

    [Fact]
    public async Task Handle_ShouldSucceed_WhenRowVersionMatchesAuthoritativeToken()
    {
        var token = Guid.NewGuid().ToByteArray();
        var command = new UpdateFacilityCommand(
            "encrypted-id",
            "BLD-B",
            "Updated Name",
            "Updated Description"
        )
        {
            RowVersion = token,
        };
        var decryptedGuid = Guid.NewGuid();
        var venueProfileId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            VenueProfileId = venueProfileId,
            Code = "BLD-A",
            Name = "Old",
            RowVersion = token,
        };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _repository
            .CodeExistsAsync(
                venueProfileId,
                command.Code,
                decryptedGuid,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
