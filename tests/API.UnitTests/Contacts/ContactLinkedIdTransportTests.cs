using API.Controllers.Contacts;
using AstraFlow.Mediator;
using Contacts.Application.Commands;
using Contacts.Application.DTOs;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Contacts;

public sealed class ContactLinkedIdTransportTests
{
    [Fact]
    public async Task Update_rejects_raw_linked_guid_and_oversized_token_before_inner_dispatch()
    {
        var sender = Substitute.For<ISender>();
        var ids = Substitute.For<IIdEncryptionService>();
        var rawGuid = Guid.NewGuid().ToString();
        var oversized = new string('A', 129);
        WireSender(sender, ids);

        var controller = CreateController(sender);
        var rawResult = await controller.Update(
            Guid.NewGuid(),
            new UpdateContactRequest
            {
                Type = ContactType.Person,
                DisplayName = "Mina",
                LinkedCustomerAccountId = rawGuid,
            }
        );
        var oversizedResult = await controller.Update(
            Guid.NewGuid(),
            new UpdateContactRequest
            {
                Type = ContactType.Person,
                DisplayName = "Mina",
                LinkedUserId = oversized,
            }
        );

        Assert.Equal(404, Assert.IsType<ObjectResult>(rawResult).StatusCode);
        Assert.Equal(404, Assert.IsType<ObjectResult>(oversizedResult).StatusCode);
        ids.DidNotReceive().TryDecrypt(rawGuid);
        ids.DidNotReceive().TryDecrypt(oversized);
        await sender
            .DidNotReceive()
            .Send(Arg.Any<UpdateContactCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_decrypts_linked_reference_tokens_before_inner_dispatch()
    {
        var sender = Substitute.For<ISender>();
        var ids = Substitute.For<IIdEncryptionService>();
        var userId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        ids.TryDecrypt("user-token").Returns(userId);
        WireSender(sender, ids);
        sender
            .Send(Arg.Any<UpdateContactCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var controller = CreateController(sender);
        var result = await controller.Update(
            contactId,
            new UpdateContactRequest
            {
                Type = ContactType.Organization,
                DisplayName = "Mina Sports",
                LinkedUserId = "user-token",
            }
        );

        Assert.IsType<NoContentResult>(result);
        await sender
            .Received(1)
            .Send(
                Arg.Is<UpdateContactCommand>(command =>
                    command.Id == contactId
                    && command.LinkedUserId == userId
                    && command.LinkedCustomerAccountId == null
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Update_returns_exact_principal_error_messages_for_invalid_linked_ids()
    {
        var sender = Substitute.For<ISender>();
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("bad-user").Returns((Guid?)null);
        ids.TryDecrypt("bad-customer").Returns((Guid?)null);
        WireSender(sender, ids);

        var controller = CreateController(sender);

        var badUser = Assert.IsType<ObjectResult>(
            await controller.Update(
                Guid.NewGuid(),
                new UpdateContactRequest
                {
                    Type = ContactType.Person,
                    DisplayName = "Mina",
                    LinkedUserId = "bad-user",
                }
            )
        );
        Assert.Equal(404, badUser.StatusCode);
        Assert.Contains("Linked User ID is invalid.", badUser.Value!.ToString());

        var badCustomer = Assert.IsType<ObjectResult>(
            await controller.Update(
                Guid.NewGuid(),
                new UpdateContactRequest
                {
                    Type = ContactType.Person,
                    DisplayName = "Mina",
                    LinkedCustomerAccountId = "bad-customer",
                }
            )
        );
        Assert.Equal(404, badCustomer.StatusCode);
        Assert.Contains("Linked Customer Account ID is invalid.", badCustomer.Value!.ToString());
    }

    private static void WireSender(ISender sender, IIdEncryptionService ids)
    {
        sender
            .Send(Arg.Any<ContactUpdateWireCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                new ContactUpdateWireCommandHandler(sender, ids).Handle(
                    ci.Arg<ContactUpdateWireCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );
    }

    private static ContactsController CreateController(ISender sender)
    {
        return new ContactsController(sender)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
    }
}
