using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using NSubstitute;
using Hrms.Application.Commands;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Tests.Commands;

using Entity = Hrms.Domain.Entities.Certification;

public sealed class UpdateCertificationCommandHandlerTests
{
    private readonly ICertificationRepository _repository = Substitute.For<ICertificationRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdateCertificationCommandHandler _handler;

    public UpdateCertificationCommandHandlerTests()
    {
        _handler = new UpdateCertificationCommandHandler(_repository, _idEncryption, _unitOfWork, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        // Arrange
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            StaffMemberId = "stf_1",
            Name = "UEFA B License",
            Issuer = "UEFA",
            IssuedOn = new DateTime(2022, 9, 10),
            ExpiresOn = new DateTime(2027, 9, 10),
        };

        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateCertificationCommand(
            "enc-id",
            "stf_1",
            "UEFA A License",
            "UEFA",
            new DateTime(2023, 3, 15),
            new DateTime(2028, 3, 15));

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.Name.Should().Be("UEFA A License");
        existing.IssuedOn.Should().Be(new DateTime(2023, 3, 15));

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        // Arrange
        _idEncryption.TryDecrypt("bad").Returns(Guid.Empty);

        var command = new UpdateCertificationCommand(
            "bad",
            "stf_1",
            "UEFA A License",
            "UEFA",
            new DateTime(2023, 3, 15),
            new DateTime(2028, 3, 15));

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var id = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("nf");

        var command = new UpdateCertificationCommand(
            "enc-id",
            "stf_1",
            "UEFA A License",
            "UEFA",
            new DateTime(2023, 3, 15),
            new DateTime(2028, 3, 15));

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
