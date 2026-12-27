using AstraFlow.Mediator;
using Contacts.Application.Commands;
using Contacts.Domain.Enums;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Contacts.Application.Tests.Commands;

public sealed class CreateContactCommandHandlerTests
{
    private readonly ISender _sender = Substitute.For<ISender>();
    private readonly CreateContactCommandHandler _handler;

    public CreateContactCommandHandlerTests() =>
        _handler = new CreateContactCommandHandler(_sender);

    [Fact]
    public async Task LegacyPersonCreate_ForwardsToAtomicTypedCommand()
    {
        var contactId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var customerAccountId = Guid.NewGuid();
        _sender
            .Send(Arg.Any<CreatePersonCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(contactId));

        var result = await _handler.Handle(
            new CreateContactCommand(ContactType.Person, "ليان", userId, customerAccountId, "stable-key"),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal(contactId, result.Value);
        await _sender
            .Received(1)
            .Send(
                Arg.Is<CreatePersonCommand>(command =>
                    command.FullName == "ليان"
                    && command.DisplayName == "ليان"
                    && command.LinkedUserId == userId
                    && command.LinkedCustomerAccountId == customerAccountId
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
        var contactId = Guid.NewGuid();
        _sender
            .Send(Arg.Any<CreateOrganizationCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(contactId));

        var result = await _handler.Handle(
            new CreateContactCommand(
                ContactType.Organization,
                "Northstar Sports",
                null,
                null,
                "stable-key"
            ),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal(contactId, result.Value);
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
            new CreateContactCommand((ContactType)42, "Name", null, null),
            CancellationToken.None
        );

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.ValidationFailed, result.Error.Code);
        Assert.Empty(_sender.ReceivedCalls());
    }
}
