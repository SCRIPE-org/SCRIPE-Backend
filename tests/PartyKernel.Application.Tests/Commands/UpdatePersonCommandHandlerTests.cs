using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AwesomeAssertions;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Commands;

public sealed class UpdatePersonCommandHandlerTests
{
    private readonly IPartyRepository _parties = Substitute.For<IPartyRepository>();
    private readonly IPartyPersonRepository _people = Substitute.For<IPartyPersonRepository>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    [Fact]
    public async Task Handle_PreservesExactUnicodeNameAndCustomDisplayName()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var party = new Party { Id = partyId, TenantId = tenantId, Type = PartyType.Person, DisplayName = "Preferred label" };
        var initialVersion = party.RowVersion!.ToArray();
        var person = new PartyPerson { Id = Guid.NewGuid(), TenantId = tenantId, PartyId = partyId, FullName = "مريم" };
        var handler = CreateHandler(tenantId);
        _parties.GetByIdAsync(partyId, Arg.Any<CancellationToken>()).Returns(party);
        _people.GetByPartyIdForUpdateAsync(partyId, Arg.Any<CancellationToken>()).Returns(person);

        var result = await handler.Handle(new UpdatePersonCommand(
            partyId, "مريم أحمد", null, "مريم", null, "أحمد")
        {
            RowVersion = initialVersion
        }, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        person.FullName.Should().Be("مريم أحمد");
        person.GivenName.Should().Be("مريم");
        person.FamilyName.Should().Be("أحمد");
        party.DisplayName.Should().Be("Preferred label");
        party.RowVersion.Should().NotEqual(initialVersion);
        await _unitOfWork.Received(1).SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(17)]
    public async Task Handle_RejectsMissingOrMalformedRowVersionWithoutMutation(int? versionLength)
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var party = new Party { Id = partyId, TenantId = tenantId, Type = PartyType.Person, DisplayName = "Current" };
        _parties.GetByIdAsync(partyId, Arg.Any<CancellationToken>()).Returns(party);

        var command = new UpdatePersonCommand(partyId, "New value", null, null, null, null)
        {
            RowVersion = versionLength is null ? null : new byte[versionLength.Value]
        };

        var result = await CreateHandler(tenantId).Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _people.DidNotReceive().GetByPartyIdForUpdateAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsStalePartyVersionWithoutMutatingProfile()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var party = new Party { Id = partyId, TenantId = tenantId, Type = PartyType.Person, DisplayName = "Current" };
        var person = new PartyPerson { Id = Guid.NewGuid(), TenantId = tenantId, PartyId = partyId, FullName = "Current" };
        _parties.GetByIdAsync(partyId, Arg.Any<CancellationToken>()).Returns(party);
        _people.GetByPartyIdForUpdateAsync(partyId, Arg.Any<CancellationToken>()).Returns(person);
        var staleVersion = Guid.NewGuid().ToByteArray();
        var command = new UpdatePersonCommand(partyId, "Stale write", null, null, null, null)
        {
            RowVersion = staleVersion
        };

        var result = await CreateHandler(tenantId).Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        person.FullName.Should().Be("Current");
        party.DisplayName.Should().Be("Current");
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UpdatesDefaultDisplayNameWhenCanonicalNameChanges()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var party = new Party { Id = partyId, TenantId = tenantId, Type = PartyType.Person, DisplayName = "One name" };
        var person = new PartyPerson { Id = Guid.NewGuid(), TenantId = tenantId, PartyId = partyId, FullName = "One name" };
        _parties.GetByIdAsync(partyId, Arg.Any<CancellationToken>()).Returns(party);
        _people.GetByPartyIdForUpdateAsync(partyId, Arg.Any<CancellationToken>()).Returns(person);

        var result = await CreateHandler(tenantId).Handle(
            new UpdatePersonCommand(partyId, "مريم", null, null, null, null)
            {
                RowVersion = party.RowVersion!.ToArray()
            }, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        party.DisplayName.Should().Be("مريم");
        person.FullName.Should().Be("مريم");
    }

    [Fact]
    public async Task Handle_ReturnsNotFoundForForeignTenantParty()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        _parties.GetByIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = partyId, TenantId = Guid.NewGuid(), Type = PartyType.Person, DisplayName = "Private" });

        var result = await CreateHandler(tenantId).Handle(
            new UpdatePersonCommand(partyId, "Name", null, null, null, null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _people.DidNotReceive().GetByPartyIdForUpdateAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsOrganizationPartyWithoutMutation()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        _parties.GetByIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = partyId, TenantId = tenantId, Type = PartyType.Organization, DisplayName = "Org" });

        var result = await CreateHandler(tenantId).Handle(
            new UpdatePersonCommand(partyId, "Name", null, null, null, null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _people.DidNotReceive().GetByPartyIdForUpdateAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RequiresTenantContext()
    {
        var result = await CreateHandler(null).Handle(
            new UpdatePersonCommand(Guid.NewGuid(), "Name", null, null, null, null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _parties.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    private UpdatePersonCommandHandler CreateHandler(Guid? tenantId)
    {
        _currentUser.TenantId.Returns(tenantId);
        _localizer.NotFound(Arg.Any<string>()).Returns("Not found");
        _localizer.Entity(Arg.Any<string>()).Returns("Party");
        return new UpdatePersonCommandHandler(_parties, _people, _unitOfWork, _currentUser, _localizer);
    }
}
