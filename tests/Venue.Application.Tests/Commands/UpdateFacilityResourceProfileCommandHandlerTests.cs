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

public sealed class UpdateFacilityResourceProfileCommandHandlerTests
{
    private readonly IFacilityResourceProfileRepository _repository =
        Substitute.For<IFacilityResourceProfileRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdateFacilityResourceProfileCommandHandler _handler;

    public UpdateFacilityResourceProfileCommandHandlerTests()
    {
        _handler = new UpdateFacilityResourceProfileCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _l,
            FacilityOperationalScopeGuardTestDouble.Allow()
        );
    }

    private static UpdateFacilityResourceProfileCommand ValidCommand(string id = "encrypted-id") =>
        new(
            id,
            "PITCH-1",
            "Updated Name",
            "Updated Description",
            "Pitch",
            null,
            OperatingDays.None,
            null,
            null,
            0,
            0,
            Array.Empty<UsageTypeInput>()
        );

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        var command = ValidCommand();
        var decryptedGuid = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            FacilityId = facilityId,
            Name = "Old Name",
            Code = "OLD",
        };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _repository
            .CodeExistsAsync(facilityId, command.Code, decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.Code.Should().Be(command.Code);
        existingEntity.Name.Should().Be(command.Name);
        existingEntity.FacilityId.Should().Be(facilityId);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var command = ValidCommand("invalid-id");
        _idEncryption.TryDecrypt(command.Id).Returns(Guid.Empty);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var command = ValidCommand();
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
    public async Task Handle_ShouldReturnConflict_WhenCodeAlreadyExistsWithinTheFacility()
    {
        var command = ValidCommand();
        var decryptedGuid = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            FacilityId = facilityId,
            Code = "OLD",
        };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _repository
            .CodeExistsAsync(facilityId, command.Code, decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenRowVersionIsStaleOrMismatched()
    {
        var originalToken = Guid.NewGuid().ToByteArray();
        var staleToken = Guid.NewGuid().ToByteArray();
        var command = ValidCommand() with { RowVersion = staleToken };
        var decryptedGuid = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            FacilityId = facilityId,
            Name = "Old Name",
            Code = "OLD",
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
