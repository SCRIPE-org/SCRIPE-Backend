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

public sealed class UpdatePersonCommandHandlerTests
{
    private readonly IContactRepository _contacts = Substitute.For<IContactRepository>();
    private readonly IPersonProfileRepository _people = Substitute.For<IPersonProfileRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    [Fact]
    public async Task Handle_PreservesExactUnicodeNameAndCustomDisplayName()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var contact = new Contact
        {
            Id = contactId,
            TenantId = tenantId,
            Type = ContactType.Person,
            DisplayName = "Preferred label",
        };
        var initialVersion = contact.RowVersion!.ToArray();
        var person = new PersonProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = contactId,
            FullName = "مريم",
        };
        var handler = CreateHandler(tenantId);
        _contacts.GetByIdAsync(contactId, Arg.Any<CancellationToken>()).Returns(contact);
        _people
            .GetByContactIdForUpdateAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(person);

        var result = await handler.Handle(
            new UpdatePersonCommand(contactId, "مريم أحمد", null, "مريم", null, "أحمد")
            {
                RowVersion = initialVersion,
            },
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        person.FullName.Should().Be("مريم أحمد");
        person.GivenName.Should().Be("مريم");
        person.FamilyName.Should().Be("أحمد");
        contact.DisplayName.Should().Be("Preferred label");
        contact.RowVersion.Should().NotEqual(initialVersion);
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(17)]
    public async Task Handle_RejectsMissingOrMalformedRowVersionWithoutMutation(int? versionLength)
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var contact = new Contact
        {
            Id = contactId,
            TenantId = tenantId,
            Type = ContactType.Person,
            DisplayName = "Current",
        };
        _contacts.GetByIdAsync(contactId, Arg.Any<CancellationToken>()).Returns(contact);

        var command = new UpdatePersonCommand(contactId, "New value", null, null, null, null)
        {
            RowVersion = versionLength is null ? null : new byte[versionLength.Value],
        };

        var result = await CreateHandler(tenantId).Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _people
            .DidNotReceive()
            .GetByContactIdForUpdateAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsStaleContactVersionWithoutMutatingProfile()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var contact = new Contact
        {
            Id = contactId,
            TenantId = tenantId,
            Type = ContactType.Person,
            DisplayName = "Current",
        };
        var person = new PersonProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = contactId,
            FullName = "Current",
        };
        _contacts.GetByIdAsync(contactId, Arg.Any<CancellationToken>()).Returns(contact);
        _people
            .GetByContactIdForUpdateAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(person);
        var staleVersion = Guid.NewGuid().ToByteArray();
        var command = new UpdatePersonCommand(contactId, "Stale write", null, null, null, null)
        {
            RowVersion = staleVersion,
        };

        var result = await CreateHandler(tenantId).Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        person.FullName.Should().Be("Current");
        contact.DisplayName.Should().Be("Current");
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UpdatesDefaultDisplayNameWhenCanonicalNameChanges()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var contact = new Contact
        {
            Id = contactId,
            TenantId = tenantId,
            Type = ContactType.Person,
            DisplayName = "One name",
        };
        var person = new PersonProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = contactId,
            FullName = "One name",
        };
        _contacts.GetByIdAsync(contactId, Arg.Any<CancellationToken>()).Returns(contact);
        _people
            .GetByContactIdForUpdateAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(person);

        var result = await CreateHandler(tenantId)
            .Handle(
                new UpdatePersonCommand(contactId, "مريم", null, null, null, null)
                {
                    RowVersion = contact.RowVersion!.ToArray(),
                },
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        contact.DisplayName.Should().Be("مريم");
        person.FullName.Should().Be("مريم");
    }

    [Fact]
    public async Task Handle_ReturnsNotFoundForForeignTenantContact()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        _contacts
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(
                new Contact
                {
                    Id = contactId,
                    TenantId = Guid.NewGuid(),
                    Type = ContactType.Person,
                    DisplayName = "Private",
                }
            );

        var result = await CreateHandler(tenantId)
            .Handle(
                new UpdatePersonCommand(contactId, "Name", null, null, null, null),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _people
            .DidNotReceive()
            .GetByContactIdForUpdateAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsOrganizationContactWithoutMutation()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        _contacts
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenantId,
                    Type = ContactType.Organization,
                    DisplayName = "Org",
                }
            );

        var result = await CreateHandler(tenantId)
            .Handle(
                new UpdatePersonCommand(contactId, "Name", null, null, null, null),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _people
            .DidNotReceive()
            .GetByContactIdForUpdateAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RequiresTenantContext()
    {
        var result = await CreateHandler(null)
            .Handle(
                new UpdatePersonCommand(Guid.NewGuid(), "Name", null, null, null, null),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _contacts.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UpdatesDateOfBirthAndIsMinorWhenProvided_C1_1()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var contact = new Contact
        {
            Id = contactId,
            TenantId = tenantId,
            Type = ContactType.Person,
            DisplayName = "Layla",
        };
        var person = new PersonProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = contactId,
            FullName = "Layla Al-Rashid",
            IsMinor = false,
            DateOfBirth = null,
        };
        _contacts.GetByIdAsync(contactId, Arg.Any<CancellationToken>()).Returns(contact);
        _people
            .GetByContactIdForUpdateAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(person);

        var dob = new DateTime(2014, 5, 15, 0, 0, 0, DateTimeKind.Utc);
        var result = await CreateHandler(tenantId)
            .Handle(
                new UpdatePersonCommand(
                    contactId,
                    "Layla Al-Rashid",
                    "Layla",
                    "Layla",
                    null,
                    "Al-Rashid",
                    dob,
                    true
                )
                {
                    RowVersion = contact.RowVersion!.ToArray(),
                },
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        person.DateOfBirth.Should().Be(dob);
        person.IsMinor.Should().BeTrue();
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateOrganizationProfile_UpdatesLegalNameDisplayNameAndTaxId_C1_1()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var contact = new Contact
        {
            Id = contactId,
            TenantId = tenantId,
            Type = ContactType.Organization,
            DisplayName = "Old Org",
        };
        var initialVersion = contact.RowVersion!.ToArray();
        var org = new OrganizationProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = contactId,
            LegalName = "Old Org LLC",
            TaxId = null,
        };
        var orgs = Substitute.For<IOrganizationProfileRepository>();
        _contacts.GetByIdAsync(contactId, Arg.Any<CancellationToken>()).Returns(contact);
        orgs.GetByContactIdForUpdateAsync(contactId, Arg.Any<CancellationToken>()).Returns(org);
        _currentUser.TenantId.Returns(tenantId);

        var orgHandler = new UpdateOrganizationCommandHandler(
            _contacts,
            orgs,
            _unitOfWork,
            _currentUser,
            _localizer
        );

        var result = await orgHandler.Handle(
            new UpdateOrganizationCommand(
                contactId,
                "New Org Legal LLC",
                "New Org Commercial",
                "300987654300003"
            )
            {
                RowVersion = initialVersion,
            },
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        org.LegalName.Should().Be("New Org Legal LLC");
        org.TaxId.Should().Be("300987654300003");
        contact.DisplayName.Should().Be("New Org Commercial");
        contact.RowVersion.Should().NotEqual(initialVersion);
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    private UpdatePersonCommandHandler CreateHandler(Guid? tenantId)
    {
        _currentUser.TenantId.Returns(tenantId);
        _localizer.NotFound(Arg.Any<string>()).Returns("Not found");
        _localizer.Entity(Arg.Any<string>()).Returns("Contact");
        return new UpdatePersonCommandHandler(
            _contacts,
            _people,
            _unitOfWork,
            _currentUser,
            _localizer
        );
    }
}
