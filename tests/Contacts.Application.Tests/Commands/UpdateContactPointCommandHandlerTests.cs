using AstraFlow.Assertions;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Contacts.Application.Tests.Commands;

using Entity = Contacts.Domain.Entities.ContactPoint;

public sealed class UpdateContactPointCommandHandlerTests
{
    private readonly IContactPointRepository _repository =
        Substitute.For<IContactPointRepository>();
    private readonly IContactRepository _contactRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly UpdateContactPointCommandHandler _handler;

    public UpdateContactPointCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _handler = new UpdateContactPointCommandHandler(
            _repository,
            _contactRepository,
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
        var contactId = Guid.NewGuid();
        var command = new UpdateContactPointCommand(
            decryptedGuid,
            contactId,
            ContactPointType.Email,
            "layla.haddad@sahara-sports.eg",
            true
        );
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            TenantId = _tenantId,
            ContactId = contactId,
            Type = ContactPointType.Phone,
            Value = "+20 100 234 5678",
            IsPrimary = false,
        };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _contactRepository
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = contactId, TenantId = _tenantId });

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
    public async Task Handle_ShouldReturnNotFound_WhenContactDoesNotExist()
    {
        // Arrange -- recovery: ContactId was previously assigned with zero existence/tenant check.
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
        _contactRepository
            .GetByIdAsync(command.ContactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existingEntity.ContactId.Should().NotBe(command.ContactId);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
