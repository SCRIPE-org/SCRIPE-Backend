using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Microsoft.Extensions.Options;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Commands;

public sealed class CreatePersonCommandHandlerTests
{
    private readonly IPartyRepository _parties = Substitute.For<IPartyRepository>();
    private readonly IPartyPersonRepository _people = Substitute.For<IPartyPersonRepository>();
    private readonly IPartyPersonCreateReceiptRepository _receipts = Substitute.For<IPartyPersonCreateReceiptRepository>();
    private readonly IPartyTenantUsageStore _partyUsage = Substitute.For<IPartyTenantUsageStore>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _features = Substitute.For<IFeatureChecker>();
    private readonly CreatePersonCommandHandler _handler;

    public CreatePersonCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _features.GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(-1);
        _partyUsage.TryReserveAsync(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
        _handler = new CreatePersonCommandHandler(
            _parties, _people, _receipts, _partyUsage, _unitOfWork, _ids, _currentUser, _features,
            Substitute.For<ILocalizer>());
    }

    [Theory]
    [InlineData("أحمد")]
    [InlineData("Ada Lovelace")]
    [InlineData("李小龍")]
    public async Task Create_PreservesEnteredFullNameWithoutInventingStructuredParts(string fullName)
    {
        var tenantId = _currentUser.TenantId!.Value;
        _ids.Encrypt(Arg.Any<Guid>()).Returns("encrypted-party-id");
        Party? party = null;
        PartyPerson? person = null;
        PartyPersonCreateReceipt? receipt = null;
        await _parties.AddAsync(Arg.Do<Party>(x => party = x), Arg.Any<CancellationToken>());
        await _people.AddAsync(Arg.Do<PartyPerson>(x => person = x), Arg.Any<CancellationToken>());
        await _receipts.AddAsync(Arg.Do<PartyPersonCreateReceipt>(x => receipt = x), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(
            new CreatePersonCommand(fullName, null, null, null, null, "retry-key"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("encrypted-party-id", result.Value);
        Assert.Equal(PartyType.Person, party!.Type);
        Assert.Equal(tenantId, party.TenantId);
        Assert.Equal(fullName, party.DisplayName);
        Assert.Equal(fullName, person!.FullName);
        Assert.Equal(party.Id, person.PartyId);
        Assert.Null(person.FirstName);
        Assert.Null(person.LastName);
        Assert.Null(person.GivenName);
        Assert.Null(person.FamilyName);
        Assert.Equal(tenantId, receipt!.TenantId);
        Assert.Equal(party.Id, receipt.PartyId);
        await _unitOfWork.Received(1).SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_UsesDisplayNameAndOptionalStructuredNamesAsProvided()
    {
        _ids.Encrypt(Arg.Any<Guid>()).Returns("encrypted-party-id");
        Party? party = null;
        PartyPerson? person = null;
        await _parties.AddAsync(Arg.Do<Party>(x => party = x), Arg.Any<CancellationToken>());
        await _people.AddAsync(Arg.Do<PartyPerson>(x => person = x), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(
            new CreatePersonCommand("Nour El Din", "Nour", "Nour", "El", "Din", "id-key"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Nour", party!.DisplayName);
        Assert.Equal("Nour El Din", person!.FullName);
        Assert.Equal("Nour", person.GivenName);
        Assert.Equal("El", person.MiddleNames);
        Assert.Equal("Din", person.FamilyName);
    }

    [Fact]
    public async Task Create_ReturnsEncryptedCanonicalPartyId()
    {
        Party? party = null;
        await _parties.AddAsync(Arg.Do<Party>(x => party = x), Arg.Any<CancellationToken>());
        var encryption = new IdEncryptionService(Options.Create(new IdEncryptionOptions()));
        var handler = new CreatePersonCommandHandler(
            _parties, _people, _receipts, _partyUsage, _unitOfWork, encryption, _currentUser, _features,
            Substitute.For<ILocalizer>());

        var result = await handler.Handle(
            new CreatePersonCommand("Encrypted ID", null, null, null, null, "encrypted-id-key"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotEqual(party!.Id.ToString(), result.Value);
        Assert.Equal(party.Id, encryption.TryDecrypt(result.Value));
    }

    [Fact]
    public async Task Create_RejectsMissingTenantBeforeReadsOrWrites()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new CreatePersonCommand("Name", null, null, null, null, "key"), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.NotAuthenticated, result.Error.Code);
        await _receipts.DidNotReceive().FindAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_ReplaysSameKeyAndSamePayloadWithoutCreatingAgain()
    {
        var command = new CreatePersonCommand("Same Person", null, null, null, null, "key");
        var tenantId = _currentUser.TenantId!.Value;
        var partyId = Guid.NewGuid();
        _receipts.FindAsync(tenantId, command.KeyHash, Arg.Any<CancellationToken>())
            .Returns(new PartyPersonCreateReceipt
            {
                Id = Guid.NewGuid(), TenantId = tenantId, KeyHash = command.KeyHash,
                RequestHash = command.RequestHash, PartyId = partyId
            });
        _ids.Encrypt(partyId).Returns("encrypted-party-id");

        var result = await _handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("encrypted-party-id", result.Value);
        await _parties.DidNotReceive().AddAsync(Arg.Any<Party>(), Arg.Any<CancellationToken>());
        await _people.DidNotReceive().AddAsync(Arg.Any<PartyPerson>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_RejectsReusingKeyForDifferentPayload()
    {
        var command = new CreatePersonCommand("New Payload", null, null, null, null, "key");
        var tenantId = _currentUser.TenantId!.Value;
        _receipts.FindAsync(tenantId, command.KeyHash, Arg.Any<CancellationToken>())
            .Returns(new PartyPersonCreateReceipt
            {
                Id = Guid.NewGuid(), TenantId = tenantId, KeyHash = command.KeyHash,
                RequestHash = "different-request-hash", PartyId = Guid.NewGuid()
            });

        var result = await _handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.AlreadyExists, result.Error.Code);
        await _parties.DidNotReceive().AddAsync(Arg.Any<Party>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_EnforcesPartyQuotaBeforeWrites()
    {
        var tenantId = _currentUser.TenantId!.Value;
        _features.GetLimitAsync(tenantId, "PartyKernel.Parties.MaxPerTenant", Arg.Any<CancellationToken>()).Returns(1);
        _partyUsage.TryReserveAsync(tenantId, 1, Arg.Any<CancellationToken>()).Returns(false);

        var result = await _handler.Handle(
            new CreatePersonCommand("At Limit", null, null, null, null, "key"), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.QuotaExceeded, result.Error.Code);
        await _parties.DidNotReceive().AddAsync(Arg.Any<Party>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_MapsQuotaConcurrencyToStableBusinessError()
    {
        _unitOfWork.SavePartyCreateChangesAsync(Arg.Any<CancellationToken>())
            .Returns(PartyCreateSaveOutcome.QuotaChangedConcurrently);

        var result = await _handler.Handle(
            new CreatePersonCommand("Concurrent Person", null, null, null, null, "quota-race-key"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.QuotaExceeded, result.Error.Code);
        Assert.Equal(Core.Application.Common.ErrorType.Validation, result.Error.Type);
    }
}
