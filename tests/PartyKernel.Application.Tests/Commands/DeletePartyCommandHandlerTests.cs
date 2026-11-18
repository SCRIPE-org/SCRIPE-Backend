using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;
using TestCommon.Helpers;

namespace PartyKernel.Application.Tests.Commands;

using Entity = PartyKernel.Domain.Entities.Party;

public sealed class DeletePartyCommandHandlerTests
{
    private readonly IPartyRepository _repository = Substitute.For<IPartyRepository>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IPartyTenantUsageStore _partyUsage = Substitute.For<IPartyTenantUsageStore>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly DeletePartyCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public DeletePartyCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _handler = new DeletePartyCommandHandler(
            _repository,
            _unitOfWork,
            _l,
            _partyUsage,
            _currentUser
        );
    }

    [Fact]
    public void Delete_command_invalidates_party_and_contact_point_read_caches()
    {
        var command = new DeletePartyCommand(Guid.NewGuid());

        command.CachePrefixesToInvalidate.Should().Contain("Parties:");
        command.CachePrefixesToInvalidate.Should().Contain("ContactPoints:");
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsDeletedSuccessfully()
    {
        // Arrange
        var command = new DeletePartyCommand(Guid.NewGuid());
        var decryptedGuid = command.Id;
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = _tenantId };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        _repository.Received(1).Delete(existingEntity);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _partyUsage.Received(1).ReleaseAsync(_tenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var command = new DeletePartyCommand(Guid.Empty);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);

        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var command = new DeletePartyCommand(Guid.NewGuid());
        var decryptedGuid = command.Id;

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectMissingTenantContextBeforeRepositoryAccess()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new DeletePartyCommand(Guid.NewGuid()),
            CancellationToken.None
        );

        result
            .ShouldBeFailure(ErrorCodes.NotAuthenticated)
            .Type.Should()
            .Be(ErrorType.Unauthorized);
        await _repository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _partyUsage
            .DidNotReceive()
            .ReleaseAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldHidePartyOwnedByAnotherTenant()
    {
        var partyId = Guid.NewGuid();
        _repository
            .GetByIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(new Entity { Id = partyId, TenantId = Guid.NewGuid() });
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(new DeletePartyCommand(partyId), CancellationToken.None);

        result.ShouldBeFailure(ErrorCodes.NotFound).Type.Should().Be(ErrorType.NotFound);
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _partyUsage
            .DidNotReceive()
            .ReleaseAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
