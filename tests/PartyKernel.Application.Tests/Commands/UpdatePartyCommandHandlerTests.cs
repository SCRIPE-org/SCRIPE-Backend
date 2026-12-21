using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Commands;

using Entity = PartyKernel.Domain.Entities.Party;

public sealed class UpdatePartyCommandHandlerTests
{
    private readonly IPartyRepository _repository = Substitute.For<IPartyRepository>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly IAdminReader _adminReader = Substitute.For<IAdminReader>();
    private readonly ICustomerAccountReader _customerAccountReader =
        Substitute.For<ICustomerAccountReader>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdatePartyCommandHandler _handler;

    public UpdatePartyCommandHandlerTests()
    {
        _handler = new UpdatePartyCommandHandler(
            _repository,
            _unitOfWork,
            _adminReader,
            _customerAccountReader,
            _l
        );
    }

    [Fact]
    public async Task Handle_ShouldUpdateEntity_WhenItExists()
    {
        // Arrange
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            Type = PartyType.Person,
            DisplayName = "Old Name",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdatePartyCommand(id, PartyType.Person, "New Name", null, null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.Type.Should().Be(PartyType.Person);
        existing.DisplayName.Should().Be("New Name");
        await _unitOfWork.Received(1).SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange

        var command = new UpdatePartyCommand(Guid.Empty, PartyType.Person, "Name", null, null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var id = Guid.NewGuid();

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        var command = new UpdatePartyCommand(id, PartyType.Person, "Name", null, null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAssignLinkedAdminId_WhenAdminExistsInSameTenant()
    {
        // Arrange
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            Type = PartyType.Person,
            DisplayName = "Old Name",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _adminReader
            .GetByIdAsync(tenantId, adminId, Arg.Any<CancellationToken>())
            .Returns(new AdminSummary(adminId, tenantId, "admin1", "admin1@example.com"));

        var command = new UpdatePartyCommand(id, PartyType.Person, "New Name", adminId, null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.LinkedAdminId.Should().Be(adminId);
        await _unitOfWork.Received(1).SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenLinkedAdminIdIsForeignOrNonExistent()
    {
        // Arrange
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var foreignAdminId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            Type = PartyType.Person,
            DisplayName = "Old Name",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _adminReader
            .GetByIdAsync(tenantId, foreignAdminId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced admin was not found."));
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdatePartyCommand(
            id,
            PartyType.Organization,
            "New Name",
            foreignAdminId,
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing.LinkedAdminId.Should().BeNull();
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenLinkedUserIdIsForeignOrNonExistent()
    {
        // Arrange
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var foreignUserId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            Type = PartyType.Person,
            DisplayName = "Old Name",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _customerAccountReader
            .GetByIdAsync(tenantId, foreignUserId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found."));
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdatePartyCommand(
            id,
            PartyType.Organization,
            "New Name",
            null,
            foreignUserId
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing.LinkedCustomerAccountId.Should().BeNull();
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ShouldReturnNotFound_WhenPartyHasNoTenantAndLinkedIdentityIsRequested(
        bool linkAdmin
    )
    {
        // The platform query scope can surface TenantId=null rows. The update
        // command must not attach tenant-scoped identities without a tenant fence.
        var id = Guid.NewGuid();
        var linkedId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = null,
            Type = PartyType.Person,
            DisplayName = "Old Name",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdatePartyCommand(
            id,
            PartyType.Person,
            "New Name",
            linkAdmin ? linkedId : null,
            linkAdmin ? null : linkedId
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing.DisplayName.Should().Be("Old Name");
        existing.LinkedAdminId.Should().BeNull();
        existing.LinkedCustomerAccountId.Should().BeNull();
        await _adminReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _customerAccountReader
            .DidNotReceiveWithAnyArgs()
            .GetByIdAsync(default, default, default);
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenPartyHasNoTenantEvenWithoutLinkedIdentities()
    {
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = null,
            Type = PartyType.Person,
            DisplayName = "Old Name",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var result = await _handler.Handle(
            new UpdatePartyCommand(id, PartyType.Person, "Changed Name", null, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing.DisplayName.Should().Be("Old Name");
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectTypeChange_WhenPartyAlreadyExists()
    {
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            Type = PartyType.Person,
            DisplayName = "Original",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var result = await _handler.Handle(
            new UpdatePartyCommand(id, PartyType.Organization, "Changed", null, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        existing.Type.Should().Be(PartyType.Person);
        existing.DisplayName.Should().Be("Original");
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }
}
