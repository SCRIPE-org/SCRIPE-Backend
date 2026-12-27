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

public sealed class CreatePersonCommandHandlerTests
{
    private readonly IContactRepository _contacts = Substitute.For<IContactRepository>();
    private readonly IPersonProfileRepository _people = Substitute.For<IPersonProfileRepository>();
    private readonly IPersonProfileCreateReceiptRepository _receipts =
        Substitute.For<IPersonProfileCreateReceiptRepository>();
    private readonly IContactTenantUsageStore _contactUsage =
        Substitute.For<IContactTenantUsageStore>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _features = Substitute.For<IFeatureChecker>();
    private readonly CreatePersonCommandHandler _handler;

    public CreatePersonCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _features
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        _contactUsage
            .TryReserveAsync(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _handler = new CreatePersonCommandHandler(
            _contacts,
            _people,
            _receipts,
            _contactUsage,
            _unitOfWork,
            _currentUser,
            _features,
            Substitute.For<ILocalizer>()
        );
    }

    [Theory]
    [InlineData("أحمد")]
    [InlineData("Ada Lovelace")]
    [InlineData("李小龍")]
    public async Task Create_PreservesEnteredFullNameWithoutInventingStructuredParts(
        string fullName
    )
    {
        var tenantId = _currentUser.TenantId!.Value;

        Contact? contact = null;
        PersonProfile? person = null;
        PersonProfileCreateReceipt? receipt = null;
        await _contacts.AddAsync(Arg.Do<Contact>(x => contact = x), Arg.Any<CancellationToken>());
        await _people.AddAsync(
            Arg.Do<PersonProfile>(x => person = x),
            Arg.Any<CancellationToken>()
        );
        await _receipts.AddAsync(
            Arg.Do<PersonProfileCreateReceipt>(x => receipt = x),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(
            new CreatePersonCommand(fullName, null, null, null, null, "retry-key"),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.NotEqual(Guid.Empty, result.Value);
        Assert.Equal(ContactType.Person, contact!.Type);
        Assert.Equal(tenantId, contact.TenantId);
        Assert.Equal(fullName, contact.DisplayName);
        Assert.Equal(fullName, person!.FullName);
        Assert.Equal(contact.Id, person.ContactId);
        Assert.Null(person.FirstName);
        Assert.Null(person.LastName);
        Assert.Null(person.GivenName);
        Assert.Null(person.FamilyName);
        Assert.Equal(tenantId, receipt!.TenantId);
        Assert.Equal(contact.Id, receipt.ContactId);
        await _unitOfWork.Received(1).SaveContactCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_UsesDisplayNameAndOptionalStructuredNamesAsProvided()
    {
        Contact? contact = null;
        PersonProfile? person = null;
        await _contacts.AddAsync(Arg.Do<Contact>(x => contact = x), Arg.Any<CancellationToken>());
        await _people.AddAsync(
            Arg.Do<PersonProfile>(x => person = x),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(
            new CreatePersonCommand("Nour El Din", "Nour", "Nour", "El", "Din", "id-key"),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal("Nour", contact!.DisplayName);
        Assert.Equal("Nour El Din", person!.FullName);
        Assert.Equal("Nour", person.GivenName);
        Assert.Equal("El", person.MiddleNames);
        Assert.Equal("Din", person.FamilyName);
    }

    [Fact]
    public async Task Create_AllowsIndependentSameNamePeopleWhenIdempotencyKeyIsOmitted()
    {
        var contacts = new List<Contact>();
        await _contacts.AddAsync(Arg.Do<Contact>(contacts.Add), Arg.Any<CancellationToken>());
        var command = new CreatePersonCommand("Same Name", null, null, null, null);

        var first = await _handler.Handle(command, CancellationToken.None);
        var second = await _handler.Handle(command, CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.NotEqual(first.Value, second.Value);
        Assert.Equal(2, contacts.Count);
        Assert.All(contacts, contact => Assert.Equal("Same Name", contact.DisplayName));
        await _receipts
            .DidNotReceive()
            .FindAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _receipts
            .DidNotReceive()
            .AddAsync(Arg.Any<PersonProfileCreateReceipt>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(2).SaveContactCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Validator_AllowsAnOmittedIdempotencyKeyButBoundsProvidedKeys()
    {
        var validator = new CreatePersonCommandValidator();

        var withoutKey = validator.Validate(
            new CreatePersonCommand("One Name", null, null, null, null)
        );
        var tooLongKey = validator.Validate(
            new CreatePersonCommand("One Name", null, null, null, null, new string('k', 201))
        );

        Assert.True(withoutKey.IsValid);
        Assert.False(tooLongKey.IsValid);
    }

    [Fact]
    public async Task Create_ReturnsInternalCanonicalContactId()
    {
        Contact? contact = null;
        await _contacts.AddAsync(Arg.Do<Contact>(x => contact = x), Arg.Any<CancellationToken>());
        var handler = new CreatePersonCommandHandler(
            _contacts,
            _people,
            _receipts,
            _contactUsage,
            _unitOfWork,
            _currentUser,
            _features,
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new CreatePersonCommand("Encrypted ID", null, null, null, null, "encrypted-id-key"),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal(contact!.Id, result.Value);
    }

    [Fact]
    public async Task Create_RejectsMissingTenantBeforeReadsOrWrites()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new CreatePersonCommand("Name", null, null, null, null, "key"),
            CancellationToken.None
        );

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.NotAuthenticated, result.Error.Code);
        await _receipts
            .DidNotReceive()
            .FindAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_ReplaysSameKeyAndSamePayloadWithoutCreatingAgain()
    {
        var command = new CreatePersonCommand("Same Person", null, null, null, null, "key");
        var tenantId = _currentUser.TenantId!.Value;
        var contactId = Guid.NewGuid();
        _receipts
            .FindAsync(tenantId, command.KeyHash!, Arg.Any<CancellationToken>())
            .Returns(
                new PersonProfileCreateReceipt
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    KeyHash = command.KeyHash!,
                    RequestHash = command.RequestHash,
                    ContactId = contactId,
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(contactId, result.Value);
        await _contacts.DidNotReceive().AddAsync(Arg.Any<Contact>(), Arg.Any<CancellationToken>());
        await _people
            .DidNotReceive()
            .AddAsync(Arg.Any<PersonProfile>(), Arg.Any<CancellationToken>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_RejectsReusingKeyForDifferentPayload()
    {
        var command = new CreatePersonCommand("New Payload", null, null, null, null, "key");
        var tenantId = _currentUser.TenantId!.Value;
        _receipts
            .FindAsync(tenantId, command.KeyHash!, Arg.Any<CancellationToken>())
            .Returns(
                new PersonProfileCreateReceipt
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    KeyHash = command.KeyHash!,
                    RequestHash = "different-request-hash",
                    ContactId = Guid.NewGuid(),
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.AlreadyExists, result.Error.Code);
        await _contacts.DidNotReceive().AddAsync(Arg.Any<Contact>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_EnforcesContactQuotaBeforeWrites()
    {
        var tenantId = _currentUser.TenantId!.Value;
        _features
            .GetLimitAsync(tenantId, "Contacts.Contacts.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(1);
        _contactUsage.TryReserveAsync(tenantId, 1, Arg.Any<CancellationToken>()).Returns(false);

        var result = await _handler.Handle(
            new CreatePersonCommand("At Limit", null, null, null, null, "key"),
            CancellationToken.None
        );

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.QuotaExceeded, result.Error.Code);
        await _contacts.DidNotReceive().AddAsync(Arg.Any<Contact>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_MapsQuotaConcurrencyToStableBusinessError()
    {
        _unitOfWork
            .SaveContactCreateChangesAsync(Arg.Any<CancellationToken>())
            .Returns(ContactCreateSaveOutcome.QuotaChangedConcurrently);

        var result = await _handler.Handle(
            new CreatePersonCommand("Concurrent Person", null, null, null, null, "quota-race-key"),
            CancellationToken.None
        );

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.QuotaExceeded, result.Error.Code);
        Assert.Equal(Core.Application.Common.ErrorType.Validation, result.Error.Type);
    }
}
