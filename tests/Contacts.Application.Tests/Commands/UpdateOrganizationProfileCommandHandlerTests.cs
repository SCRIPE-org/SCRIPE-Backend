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

using Entity = Contacts.Domain.Entities.OrganizationProfile;

public sealed class UpdateOrganizationProfileCommandHandlerTests
{
    private readonly IOrganizationProfileRepository _repository =
        Substitute.For<IOrganizationProfileRepository>();
    private readonly IContactRepository _partyRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdateOrganizationProfileCommandHandler _handler;

    public UpdateOrganizationProfileCommandHandlerTests()
    {
        _handler = new UpdateOrganizationProfileCommandHandler(
            _repository,
            _partyRepository,
            _unitOfWork,
            _l
        );
    }

    [Fact]
    public async Task Handle_ShouldUpdateEntity_WhenItExists()
    {
        var id = Guid.NewGuid();
        var existingPartyId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            ContactId = existingPartyId,
            LegalName = "Old Legal Name",
            TaxId = "EG-0000000",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var newPartyId = existingPartyId;
        _partyRepository
            .GetByIdAsync(newPartyId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = newPartyId, Type = ContactType.Organization });
        var command = new UpdateOrganizationProfileCommand(
            id,
            newPartyId,
            "Sahara Sports Complex LLC",
            "EG-4471928"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.ContactId.Should().Be(existingPartyId);
        existing.LegalName.Should().Be("Sahara Sports Complex LLC");
        existing.TaxId.Should().Be("EG-4471928");
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var command = new UpdateOrganizationProfileCommand(
            Guid.Empty,
            Guid.NewGuid(),
            "Sahara Sports Complex LLC",
            "EG-4471928"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var id = Guid.NewGuid();

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        var command = new UpdateOrganizationProfileCommand(
            id,
            Guid.NewGuid(),
            "Sahara Sports Complex LLC",
            "EG-4471928"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenPartyDoesNotExist()
    {
        // Arrange -- recovery: ContactId was previously assigned with zero existence/tenant check.
        var id = Guid.NewGuid();
        var existing = new Entity { Id = id };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdateOrganizationProfileCommand(
            id,
            Guid.NewGuid(),
            "Sahara Sports Complex LLC",
            "EG-4471928"
        );
        _partyRepository
            .GetByIdAsync(command.ContactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenPartyTypeIsNotOrganization()
    {
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            ContactId = Guid.NewGuid(),
            LegalName = "Old Legal Name",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var newPartyId = Guid.NewGuid();
        _partyRepository
            .GetByIdAsync(newPartyId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = newPartyId, Type = ContactType.Person });
        var command = new UpdateOrganizationProfileCommand(
            id,
            newPartyId,
            "Sahara Sports Complex LLC",
            "EG-4471928"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenReassignedPartyAlreadyHasAnotherOrganizationRecord()
    {
        var tenantId = Guid.NewGuid();
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            ContactId = Guid.NewGuid(),
            LegalName = "Old Legal Name",
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var newPartyId = Guid.NewGuid();
        _partyRepository
            .GetByIdAsync(newPartyId, Arg.Any<CancellationToken>())
            .Returns(
                new Contact
                {
                    Id = newPartyId,
                    TenantId = tenantId,
                    Type = ContactType.Organization,
                }
            );
        _repository
            .ContactIdExistsAsync(newPartyId, tenantId, id, Arg.Any<CancellationToken>())
            .Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");
        var command = new UpdateOrganizationProfileCommand(
            id,
            newPartyId,
            "Sahara Sports Complex LLC",
            "EG-4471928"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectPartyIdReassignment()
    {
        var childId = Guid.NewGuid();
        var originalPartyId = Guid.NewGuid();
        var otherPartyId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = childId,
            ContactId = originalPartyId,
            LegalName = "Original LLC",
        };

        _repository.GetByIdAsync(childId, Arg.Any<CancellationToken>()).Returns(existing);
        _partyRepository
            .GetByIdAsync(otherPartyId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = otherPartyId, Type = ContactType.Organization });

        var result = await _handler.Handle(
            new UpdateOrganizationProfileCommand(childId, otherPartyId, "Changed LLC", null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        existing.ContactId.Should().Be(originalPartyId);
        existing.LegalName.Should().Be("Original LLC");
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }
}
