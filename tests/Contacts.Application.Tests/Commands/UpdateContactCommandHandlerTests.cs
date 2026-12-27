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

using Entity = Contacts.Domain.Entities.Contact;

public sealed class UpdateContactCommandHandlerTests
{
    private readonly IContactRepository _repository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly IUserReader _userReader = Substitute.For<IUserReader>();
    private readonly ICustomerAccountReader _customerAccountReader =
        Substitute.For<ICustomerAccountReader>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdateContactCommandHandler _handler;

    public UpdateContactCommandHandlerTests()
    {
        _handler = new UpdateContactCommandHandler(
            _repository,
            _unitOfWork,
            _l,
            _userReader,
            _customerAccountReader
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
            Type = ContactType.Person,
            DisplayName = "Old Name",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateContactCommand(id, ContactType.Person, "New Name", null, null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.Type.Should().Be(ContactType.Person);
        existing.DisplayName.Should().Be("New Name");
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StandaloneEdit_UpdatesAnUnlinkedContact()
    {
        var existing = ExistingContact();
        var standalone = new UpdateContactCommandHandler(_repository, _unitOfWork, _l);
        var command = new UpdateContactCommand(existing.Id, existing.Type, "Renamed", null, null);

        var result = await standalone.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.DisplayName.Should().Be("Renamed");
        existing.LinkedUserId.Should().BeNull();
        existing.LinkedCustomerAccountId.Should().BeNull();
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true, "add")]
    [InlineData(true, "replace")]
    [InlineData(true, "remove")]
    [InlineData(true, "retain")]
    [InlineData(false, "add")]
    [InlineData(false, "replace")]
    [InlineData(false, "remove")]
    [InlineData(false, "retain")]
    public async Task StandaloneEdit_RejectsAnyLinkWithoutItsReaderBeforeMutation(
        bool linkUser,
        string operation
    )
    {
        Guid? original = operation == "add" ? null : Guid.NewGuid();
        Guid? next = operation switch
        {
            "remove" => null,
            "retain" => original,
            _ => Guid.NewGuid(),
        };
        var existing = ExistingContact(linkUser ? original : null, linkUser ? null : original);
        var originalVersion = existing.RowVersion;
        var standalone = new UpdateContactCommandHandler(_repository, _unitOfWork, _l);
        var command = new UpdateContactCommand(
            existing.Id,
            existing.Type,
            "Renamed",
            linkUser ? next : null,
            linkUser ? null : next
        );

        var result = await standalone.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Error.Problem");
        existing.DisplayName.Should().Be("Original");
        existing.LinkedUserId.Should().Be(linkUser ? original : null);
        existing.LinkedCustomerAccountId.Should().Be(linkUser ? null : original);
        existing.RowVersion.Should().BeSameAs(originalVersion);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConnectedEdit_RevalidatesUnchangedLinksAgainstTheContactTenant()
    {
        var existing = ExistingContact(Guid.NewGuid(), Guid.NewGuid());
        var tenant = existing.TenantId!.Value;
        var user = existing.LinkedUserId!.Value;
        var account = existing.LinkedCustomerAccountId!.Value;
        var command = new UpdateContactCommand(
            existing.Id,
            existing.Type,
            "Renamed",
            user,
            account
        );
        _userReader
            .GetByIdAsync(tenant, user, Arg.Any<CancellationToken>())
            .Returns(new UserSummary(user, tenant, "user", "user@example.com"));
        _customerAccountReader
            .GetByIdAsync(tenant, account, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "Customer account unavailable."));

        var result = await _handler.Handle(command, CancellationToken.None);

        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing.DisplayName.Should().Be("Original");
        await _userReader.Received(1).GetByIdAsync(tenant, user, Arg.Any<CancellationToken>());
        await _customerAccountReader
            .Received(1)
            .GetByIdAsync(tenant, account, Arg.Any<CancellationToken>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StandaloneEdit_RejectsStaleUpdatesBeforeMutation()
    {
        var existing = ExistingContact();
        var standalone = new UpdateContactCommandHandler(_repository, _unitOfWork, _l);
        var command = new UpdateContactCommand(existing.Id, existing.Type, "Renamed", null, null)
        {
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        var result = await standalone.Handle(command, CancellationToken.None);

        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        existing.DisplayName.Should().Be("Original");
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    private Entity ExistingContact(Guid? user = null, Guid? account = null)
    {
        var existing = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            Type = ContactType.Person,
            DisplayName = "Original",
            LinkedUserId = user,
            LinkedCustomerAccountId = account,
        };
        _repository.GetByIdAsync(existing.Id, Arg.Any<CancellationToken>()).Returns(existing);
        return existing;
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange

        var command = new UpdateContactCommand(Guid.Empty, ContactType.Person, "Name", null, null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var id = Guid.NewGuid();

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        var command = new UpdateContactCommand(id, ContactType.Person, "Name", null, null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAssignLinkedUserId_WhenUserExistsInSameTenant()
    {
        // Arrange
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            Type = ContactType.Person,
            DisplayName = "Old Name",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _userReader
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(new UserSummary(userId, tenantId, "user1", "admin1@example.com"));

        var command = new UpdateContactCommand(id, ContactType.Person, "New Name", userId, null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.LinkedUserId.Should().Be(userId);
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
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
            Type = ContactType.Person,
            DisplayName = "Old Name",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _userReader
            .GetByIdAsync(tenantId, foreignUserId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found."));
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdateContactCommand(
            id,
            ContactType.Organization,
            "New Name",
            foreignUserId,
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing.LinkedUserId.Should().BeNull();
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenLinkedCustomerAccountIdIsForeignOrNonExistent()
    {
        // Arrange
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var foreignCustomerAccountId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            Type = ContactType.Person,
            DisplayName = "Old Name",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _customerAccountReader
            .GetByIdAsync(tenantId, foreignCustomerAccountId, Arg.Any<CancellationToken>())
            .Returns(
                Error.NotFound(
                    ErrorCodes.NotFound,
                    "The referenced customer account was not found."
                )
            );
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdateContactCommand(
            id,
            ContactType.Organization,
            "New Name",
            null,
            foreignCustomerAccountId
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing.LinkedCustomerAccountId.Should().BeNull();
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ShouldReturnNotFound_WhenContactHasNoTenantAndLinkedIdentityIsRequested(
        bool linkUser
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
            Type = ContactType.Person,
            DisplayName = "Old Name",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateContactCommand(
            id,
            ContactType.Person,
            "New Name",
            linkUser ? linkedId : null,
            linkUser ? null : linkedId
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing.DisplayName.Should().Be("Old Name");
        existing.LinkedUserId.Should().BeNull();
        existing.LinkedCustomerAccountId.Should().BeNull();
        await _userReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _customerAccountReader
            .DidNotReceiveWithAnyArgs()
            .GetByIdAsync(default, default, default);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenContactHasNoTenantEvenWithoutLinkedIdentities()
    {
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = null,
            Type = ContactType.Person,
            DisplayName = "Old Name",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var result = await _handler.Handle(
            new UpdateContactCommand(id, ContactType.Person, "Changed Name", null, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing.DisplayName.Should().Be("Old Name");
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectTypeChange_WhenContactAlreadyExists()
    {
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            Type = ContactType.Person,
            DisplayName = "Original",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var result = await _handler.Handle(
            new UpdateContactCommand(id, ContactType.Organization, "Changed", null, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        existing.Type.Should().Be(ContactType.Person);
        existing.DisplayName.Should().Be("Original");
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }
}
