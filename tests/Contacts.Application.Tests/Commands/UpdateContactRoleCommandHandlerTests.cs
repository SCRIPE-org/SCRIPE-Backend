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

using Entity = Contacts.Domain.Entities.ContactRole;

public sealed class UpdateContactRoleCommandHandlerTests
{
    private readonly IContactRoleRepository _repository = Substitute.For<IContactRoleRepository>();
    private readonly IContactRepository _contactRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly UpdateContactRoleCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public UpdateContactRoleCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _handler = new UpdateContactRoleCommandHandler(
            _repository,
            _contactRepository,
            _unitOfWork,
            _l,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        var newContactId = Guid.NewGuid();
        var newValidFrom = DateTime.UtcNow;
        var newValidTo = DateTime.UtcNow.AddYears(2);
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdateContactRoleCommand(
            decryptedGuid,
            newContactId,
            ContactRoleType.Vendor,
            newValidFrom,
            newValidTo
        );
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            TenantId = _tenantId,
            ContactId = Guid.NewGuid(),
            RoleType = ContactRoleType.Customer,
            ValidFrom = DateTime.UtcNow.AddYears(-1),
            ValidTo = null,
        };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _contactRepository
            .GetByIdAsync(newContactId, Arg.Any<CancellationToken>())
            .Returns(
                new Contacts.Domain.Entities.Contact { Id = newContactId, TenantId = _tenantId }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.ContactId.Should().Be(newContactId);
        existingEntity.RoleType.Should().Be(ContactRoleType.Vendor);
        existingEntity.ValidFrom.Should().Be(newValidFrom);
        existingEntity.ValidTo.Should().Be(newValidTo);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        var command = new UpdateContactRoleCommand(
            Guid.Empty,
            Guid.NewGuid(),
            ContactRoleType.Booker,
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
        var command = new UpdateContactRoleCommand(
            decryptedGuid,
            Guid.NewGuid(),
            ContactRoleType.Partner,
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
    public async Task Handle_ShouldReturnNotFound_WhenContactDoesNotExist()
    {
        // Arrange -- recovery: ContactId was previously assigned with zero existence/tenant check.
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdateContactRoleCommand(
            decryptedGuid,
            Guid.NewGuid(),
            ContactRoleType.Customer,
            DateTime.UtcNow,
            null
        );
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = _tenantId };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _contactRepository
            .GetByIdAsync(command.ContactId, Arg.Any<CancellationToken>())
            .Returns((Contacts.Domain.Entities.Contact?)null);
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
        var command = new UpdateContactRoleCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            ContactRoleType.Customer,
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
            new UpdateContactRoleCommand(
                roleId,
                Guid.NewGuid(),
                ContactRoleType.Customer,
                DateTime.UtcNow,
                null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _contactRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsContactFromAnotherTenant()
    {
        var roleId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        _repository
            .GetByIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(new Entity { Id = roleId, TenantId = _tenantId });
        _contactRepository
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(
                new Contacts.Domain.Entities.Contact { Id = contactId, TenantId = Guid.NewGuid() }
            );
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new UpdateContactRoleCommand(
                roleId,
                contactId,
                ContactRoleType.Customer,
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
