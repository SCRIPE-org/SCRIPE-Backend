using API.Controllers.Contacts;
using AstraFlow.Mediator;
using Contacts.Application.Commands;
using Contacts.Application.DTOs;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Contacts;

public sealed class PartyLinkedIdTransportTests
{
    [Fact]
    public async Task Update_rejects_raw_linked_guid_before_dispatch()
    {
        var sender = Substitute.For<ISender>();
        var ids = Substitute.For<IIdEncryptionService>();
        var rawGuid = Guid.NewGuid().ToString();
        ids.TryDecrypt(rawGuid).Returns((Guid?)null);

        var controller = CreateController(sender, ids);
        var result = await controller.Update(
            "party-token",
            new UpdateContactRequest
            {
                Type = ContactType.Person,
                DisplayName = "Mina",
                LinkedCustomerAccountId = rawGuid,
            }
        );

        Assert.Equal(404, Assert.IsType<ObjectResult>(result).StatusCode);
        await sender
            .DidNotReceive()
            .Send(Arg.Any<UpdateContactCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_decrypts_linked_reference_tokens_before_dispatch()
    {
        var sender = Substitute.For<ISender>();
        var ids = Substitute.For<IIdEncryptionService>();
        var userId = Guid.NewGuid();
        ids.TryDecrypt("user-token").Returns(userId);
        var contactId = Guid.NewGuid();
        ids.TryDecrypt("contact-token").Returns(contactId);
        sender
            .Send(Arg.Any<UpdateContactCommand>(), Arg.Any<CancellationToken>())
            .Returns(Core.Application.Common.Result.Success());

        var controller = CreateController(sender, ids);
        var result = await controller.Update(
            "contact-token",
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
        var contactId = Guid.NewGuid();
        ids.TryDecrypt("contact-token").Returns(contactId);
        ids.TryDecrypt("bad-user").Returns((Guid?)null);
        ids.TryDecrypt("bad-customer").Returns((Guid?)null);

        var controller = CreateController(sender, ids);

        var badUser = Assert.IsType<ObjectResult>(
            await controller.Update(
                "contact-token",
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
                "contact-token",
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

    private static ContactsController CreateController(ISender sender, IIdEncryptionService ids)
    {
        return new ContactsController(sender, ids)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
    }
}
