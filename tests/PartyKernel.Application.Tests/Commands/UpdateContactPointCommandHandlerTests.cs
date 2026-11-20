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

using Entity = PartyKernel.Domain.Entities.ContactPoint;

public sealed class UpdateContactPointCommandHandlerTests
{
    private readonly IContactPointRepository _repository =
        Substitute.For<IContactPointRepository>();
    private readonly IPartyRepository _partyRepository = Substitute.For<IPartyRepository>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly UpdateContactPointCommandHandler _handler;

    public UpdateContactPointCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _handler = new UpdateContactPointCommandHandler(
            _repository,
            _partyRepository,
            _unitOfWork,
            _l,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReject_WhenTenantContextIsMissing()
    {
        _currentUser.TenantId.Returns((Guid?)null);
        var command = new UpdateContactPointCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            ContactPointType.Email,
            "contact@example.test",
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _repository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReject_WhenTenantContextIsEmpty()
    {
        _currentUser.TenantId.Returns(Guid.Empty);
        var command = new UpdateContactPointCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            ContactPointType.Email,
            "contact@example.test",
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _repository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        var decryptedGuid = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var command = new UpdateContactPointCommand(
            decryptedGuid,
            partyId,
            ContactPointType.Email,
            "layla.haddad@sahara-sports.eg",
            true
        );
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            PartyId = partyId,
            Type = ContactPointType.Phone,
            Value = "+20 100 234 5678",
            IsPrimary = false,
        };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _partyRepository
            .GetByIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = partyId });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.Type.Should().Be(command.Type);
        existingEntity.Value.Should().Be(command.Value);
        existingEntity.IsPrimary.Should().Be(command.IsPrimary);

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdateContactPointCommand(
            decryptedGuid,
            Guid.NewGuid(),
            ContactPointType.Email,
            "layla.haddad@sahara-sports.eg",
            true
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
        var command = new UpdateContactPointCommand(
            decryptedGuid,
            Guid.NewGuid(),
            ContactPointType.Email,
            "layla.haddad@sahara-sports.eg",
            true
        );
        var existingEntity = new Entity { Id = decryptedGuid };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _partyRepository
            .GetByIdAsync(command.PartyId, Arg.Any<CancellationToken>())
            .Returns((Party?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existingEntity.PartyId.Should().NotBe(command.PartyId);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
