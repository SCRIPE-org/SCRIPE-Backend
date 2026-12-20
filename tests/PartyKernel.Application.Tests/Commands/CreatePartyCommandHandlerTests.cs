using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.Commands;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Application.Tests.Commands;

public sealed class CreatePartyCommandHandlerTests
{
    private readonly ISender _sender = Substitute.For<ISender>();
    private readonly CreatePartyCommandHandler _handler;

    public CreatePartyCommandHandlerTests() => _handler = new CreatePartyCommandHandler(_sender);

    [Fact]
    public async Task LegacyPersonCreate_ForwardsToAtomicTypedCommand()
    {
        var partyId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        _sender
            .Send(Arg.Any<CreatePersonCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(partyId));

        var result = await _handler.Handle(
            new CreatePartyCommand(PartyType.Person, "ليان", adminId, userId, "stable-key"),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal(partyId, result.Value);
        await _sender
            .Received(1)
            .Send(
                Arg.Is<CreatePersonCommand>(command =>
                    command.FullName == "ليان"
                    && command.DisplayName == "ليان"
                    && command.LinkedAdminId == adminId
                    && command.LinkedCustomerAccountId == userId
                    && command.IdempotencyKey == "stable-key"
                ),
                Arg.Any<CancellationToken>()
            );
        await _sender
            .DidNotReceive()
            .Send(Arg.Any<CreateOrganizationCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LegacyOrganizationCreate_ForwardsEnteredNameAsSeparateLegalAndDisplayFields()
    {
        var partyId = Guid.NewGuid();
        _sender
            .Send(Arg.Any<CreateOrganizationCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(partyId));

        var result = await _handler.Handle(
            new CreatePartyCommand(
                PartyType.Organization,
                "Northstar Sports",
                null,
                null,
                "stable-key"
            ),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal(partyId, result.Value);
        await _sender
            .Received(1)
            .Send(
                Arg.Is<CreateOrganizationCommand>(command =>
                    command.LegalName == "Northstar Sports"
                    && command.DisplayName == "Northstar Sports"
                    && command.IdempotencyKey == "stable-key"
                ),
                Arg.Any<CancellationToken>()
            );
        await _sender
            .DidNotReceive()
            .Send(Arg.Any<CreatePersonCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LegacyCreate_RejectsUnknownTypeWithoutDispatch()
    {
        var result = await _handler.Handle(
            new CreatePartyCommand((PartyType)42, "Name", null, null),
            CancellationToken.None
        );

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.ValidationFailed, result.Error.Code);
        Assert.Empty(_sender.ReceivedCalls());
    }
}
