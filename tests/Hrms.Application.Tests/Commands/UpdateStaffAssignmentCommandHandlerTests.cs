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

using Entity = Hrms.Domain.Entities.StaffAssignment;

public sealed class UpdateStaffAssignmentCommandHandlerTests
{
    private readonly IStaffAssignmentRepository _repository = Substitute.For<IStaffAssignmentRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdateStaffAssignmentCommandHandler _handler;

    public UpdateStaffAssignmentCommandHandlerTests()
    {
        _handler = new UpdateStaffAssignmentCommandHandler(_repository, _idEncryption, _unitOfWork, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenAssignmentIsUpdatedSuccessfully()
    {
        // Arrange
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            StaffMemberId = "stf_1",
            OrganizationUnitId = "site_9",
            AssignmentType = "Primary",
            ValidFrom = new DateTime(2025, 3, 1),
            ValidTo = null,
        };

        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateStaffAssignmentCommand(
            "enc-id", "stf_2", "site_12", "Secondary", new DateTime(2025, 9, 1), new DateTime(2026, 6, 30));

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.StaffMemberId.Should().Be("stf_2");
        existing.OrganizationUnitId.Should().Be("site_12");
        existing.AssignmentType.Should().Be("Secondary");
        existing.ValidTo.Should().Be(new DateTime(2026, 6, 30));

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        // Arrange
        _idEncryption.TryDecrypt("bad").Returns(Guid.Empty);

        var command = new UpdateStaffAssignmentCommand(
            "bad", "stf_2", "site_12", "Secondary", new DateTime(2025, 9, 1), null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenAssignmentDoesNotExist()
    {
        // Arrange
        var id = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("nf");

        var command = new UpdateStaffAssignmentCommand(
            "enc-id", "stf_2", "site_12", "Secondary", new DateTime(2025, 9, 1), null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
