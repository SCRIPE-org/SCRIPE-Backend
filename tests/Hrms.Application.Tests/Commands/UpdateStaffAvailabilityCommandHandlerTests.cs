using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;

namespace Hrms.Application.Tests.Commands;

using Entity = Hrms.Domain.Entities.StaffAvailability;

public sealed class UpdateStaffAvailabilityCommandHandlerTests
{
    private readonly IStaffAvailabilityRepository _repository =
        Substitute.For<IStaffAvailabilityRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IStaffReader _staffReader = Substitute.For<IStaffReader>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IStaffMemberRepository _staffRepository =
        Substitute.For<IStaffMemberRepository>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly Guid _defaultTenantId = Guid.NewGuid();
    private readonly Guid _staff1Id = Guid.NewGuid();
    private readonly Guid _staff2Id = Guid.NewGuid();
    private readonly UpdateStaffAvailabilityCommandHandler _handler;

    public UpdateStaffAvailabilityCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(_defaultTenantId);
        _idEncryption.TryDecrypt("stf_1").Returns(_staff1Id);
        _idEncryption.TryDecrypt("stf_2").Returns(_staff2Id);
        _staffRepository
            .GetByIdAsync(_staff1Id, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = _staff1Id, TenantId = _defaultTenantId });
        _staffRepository
            .GetByIdAsync(_staff2Id, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = _staff2Id, TenantId = _defaultTenantId });
        _staffReader
            .GetByIdAsync(_defaultTenantId, _staff1Id, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(
                    _staff1Id,
                    _defaultTenantId,
                    "Test Staff",
                    "test@example.com",
                    true
                )
            );
        _staffReader
            .GetByIdAsync(_defaultTenantId, _staff2Id, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(
                    _staff2Id,
                    _defaultTenantId,
                    "Test Staff",
                    "test@example.com",
                    true
                )
            );
        _scopeResolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _handler = new UpdateStaffAvailabilityCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _staffReader,
            _l,
            _currentUser,
            _staffRepository,
            _scopeResolver
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        // Arrange
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = _defaultTenantId,
            StaffMemberId = "stf_1",
            DayOfWeek = 1,
            StartTime = "16:00",
            EndTime = "20:00",
            IsAvailable = true,
        };
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateStaffAvailabilityCommand(
            "enc-id",
            "stf_2",
            3,
            "17:00",
            "21:00",
            false
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.StaffMemberId.Should().Be("stf_2");
        existing.DayOfWeek.Should().Be(3);
        existing.StartTime.Should().Be("17:00");
        existing.IsAvailable.Should().BeFalse();

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        // Arrange
        _idEncryption.TryDecrypt("bad").Returns(Guid.Empty);
        var command = new UpdateStaffAvailabilityCommand("bad", "stf_1", 1, "16:00", "20:00", true);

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

        var command = new UpdateStaffAvailabilityCommand(
            "enc-id",
            "stf_1",
            1,
            "16:00",
            "20:00",
            true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenStaffMemberIdIsMalformed()
    {
        // Arrange -- the availability row itself is found, but the new StaffMemberId does
        // not decrypt to anything, so the reassignment must fail closed before saving.
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = _defaultTenantId,
            StaffMemberId = "stf_1",
            DayOfWeek = 1,
            StartTime = "16:00",
            EndTime = "20:00",
            IsAvailable = true,
        };
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _idEncryption.TryDecrypt("not-a-real-token").Returns((Guid?)null);

        var command = new UpdateStaffAvailabilityCommand(
            "enc-id",
            "not-a-real-token",
            3,
            "17:00",
            "21:00",
            false
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        existing
            .StaffMemberId.Should()
            .Be("stf_1", "a failed validation must not mutate the entity");
        await _staffReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenStaffMemberIsForeignTenantOrNonExistent()
    {
        // Arrange -- decrypts fine, but the reader can't resolve it in the caller's own
        // tenant (either it doesn't exist at all, or it belongs to a different tenant --
        // enumeration-safe: both produce the identical outcome).
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var foreignStaffId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            StaffMemberId = "stf_1",
            DayOfWeek = 1,
            StartTime = "16:00",
            EndTime = "20:00",
            IsAvailable = true,
        };
        _currentUser.TenantId.Returns(tenantId);
        _staffRepository
            .GetByIdAsync(_staff1Id, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = _staff1Id, TenantId = tenantId });
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _idEncryption.TryDecrypt("stf_foreign").Returns(foreignStaffId);
        _staffReader
            .GetByIdAsync(tenantId, foreignStaffId, Arg.Any<CancellationToken>())
            .Returns(
                Error.NotFound(ErrorCodes.NotFound, "The referenced staff member was not found.")
            );
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdateStaffAvailabilityCommand(
            "enc-id",
            "stf_foreign",
            3,
            "17:00",
            "21:00",
            false
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing
            .StaffMemberId.Should()
            .Be("stf_1", "a failed validation must not mutate the entity");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
