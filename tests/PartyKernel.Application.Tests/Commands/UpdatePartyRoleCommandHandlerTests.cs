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

using Entity = PartyKernel.Domain.Entities.PartyRole;

public sealed class UpdatePartyRoleCommandHandlerTests
{
    private readonly IPartyRoleRepository _repository = Substitute.For<IPartyRoleRepository>();
    private readonly IPartyRepository _partyRepository = Substitute.For<IPartyRepository>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly UpdatePartyRoleCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public UpdatePartyRoleCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _handler = new UpdatePartyRoleCommandHandler(
            _repository,
            _partyRepository,
            _unitOfWork,
            _l,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        var newPartyId = Guid.NewGuid();
        var newValidFrom = DateTime.UtcNow;
        var newValidTo = DateTime.UtcNow.AddYears(2);
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdatePartyRoleCommand(
            decryptedGuid,
            newPartyId,
            PartyRoleType.Vendor,
            newValidFrom,
            newValidTo
        );
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            TenantId = _tenantId,
            PartyId = Guid.NewGuid(),
            RoleType = PartyRoleType.Customer,
            ValidFrom = DateTime.UtcNow.AddYears(-1),
            ValidTo = null,
        };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _partyRepository
            .GetByIdAsync(newPartyId, Arg.Any<CancellationToken>())
            .Returns(
                new PartyKernel.Domain.Entities.Party { Id = newPartyId, TenantId = _tenantId }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.PartyId.Should().Be(newPartyId);
        existingEntity.RoleType.Should().Be(PartyRoleType.Vendor);
        existingEntity.ValidFrom.Should().Be(newValidFrom);
        existingEntity.ValidTo.Should().Be(newValidTo);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        var command = new UpdatePartyRoleCommand(
            Guid.Empty,
            Guid.NewGuid(),
            PartyRoleType.Booker,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdatePartyRoleCommand(
            decryptedGuid,
            Guid.NewGuid(),
            PartyRoleType.Partner,
            DateTime.UtcNow,
            null
        );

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
    public async Task Handle_ShouldReturnNotFound_WhenPartyDoesNotExist()
    {
        // Arrange -- recovery: PartyId was previously assigned with zero existence/tenant check.
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdatePartyRoleCommand(
            decryptedGuid,
            Guid.NewGuid(),
            PartyRoleType.Customer,
            DateTime.UtcNow,
            null
        );
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = _tenantId };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _partyRepository
            .GetByIdAsync(command.PartyId, Arg.Any<CancellationToken>())
            .Returns((PartyKernel.Domain.Entities.Party?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsMissingTenantContextBeforeRepositoryAccess()
    {
        _currentUser.TenantId.Returns((Guid?)null);
        var command = new UpdatePartyRoleCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyRoleType.Customer,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
        await _repository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsRoleFromAnotherTenant()
    {
        var roleId = Guid.NewGuid();
        _repository
            .GetByIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(new Entity { Id = roleId, TenantId = Guid.NewGuid() });
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new UpdatePartyRoleCommand(
                roleId,
                Guid.NewGuid(),
                PartyRoleType.Customer,
                DateTime.UtcNow,
                null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _partyRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsPartyFromAnotherTenant()
    {
        var roleId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        _repository
            .GetByIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(new Entity { Id = roleId, TenantId = _tenantId });
        _partyRepository
            .GetByIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(
                new PartyKernel.Domain.Entities.Party { Id = partyId, TenantId = Guid.NewGuid() }
            );
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new UpdatePartyRoleCommand(
                roleId,
                partyId,
                PartyRoleType.Customer,
                DateTime.UtcNow,
                null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
