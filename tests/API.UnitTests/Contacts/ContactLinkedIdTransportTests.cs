using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Contacts.Application.Commands;
using Contacts.Application.DTOs;
using Contacts.Domain.Enums;

namespace API.UnitTests.Contacts;

public sealed class PartyLinkedIdTransportTests
{
    [Fact]
    public async Task Create_decrypts_linked_reference_tokens_before_dispatch()
    {
        var sender = Substitute.For<ISender>();
        var ids = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("person-profiles.create").Returns(true);
        var adminId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        ids.TryDecrypt("admin-token").Returns(adminId);
        var contactId = Guid.NewGuid();
        ids.TryDecrypt("party-token").Returns(contactId);
        ids.TryDecrypt("user-token").Returns(userId);
        sender
            .Send(Arg.Any<CreateContactCommand>(), Arg.Any<CancellationToken>())
            .Returns(Core.Application.Common.Result.Success(Guid.NewGuid()));

        var ambient = new Core.Application.Idempotency.IdempotencyContext();
        ambient.SetIdempotencyKey("stable-create-key");
        using var _ = Core.Application.Idempotency.IdempotencyContext.BeginAmbientScope(ambient);

        var controller = CreateController(sender, ids, currentUser);
        var result = await controller.Create(
            new CreateContactRequest
            {
                Type = ContactType.Person,
                DisplayName = "Mina",
                LinkedUserId = "admin-token",
                LinkedCustomerAccountId = "user-token",
            }
        );

        Assert.IsType<CreatedAtActionResult>(result);
        await sender
            .Received(1)
            .Send(
                Arg.Is<CreateContactCommand>(command =>
                    command.LinkedUserId == adminId
                    && command.LinkedCustomerAccountId == userId
                    && command.IdempotencyKey == "stable-create-key"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Create_rejects_raw_linked_guid_before_dispatch()
    {
        var sender = Substitute.For<ISender>();
        var ids = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("person-profiles.create").Returns(true);
        var rawGuid = Guid.NewGuid().ToString();
        ids.TryDecrypt(rawGuid).Returns((Guid?)null);

        var controller = CreateController(sender, ids, currentUser);
        var result = await controller.Create(
            new CreateContactRequest
            {
                Type = ContactType.Person,
                DisplayName = "Mina",
                LinkedUserId = rawGuid,
            }
        );

        Assert.Equal(404, Assert.IsType<ObjectResult>(result).StatusCode);
        await sender
            .DidNotReceive()
            .Send(Arg.Any<CreateContactCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_rejects_raw_linked_guid_before_dispatch()
    {
        var sender = Substitute.For<ISender>();
        var ids = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var rawGuid = Guid.NewGuid().ToString();
        ids.TryDecrypt(rawGuid).Returns((Guid?)null);

        var controller = CreateController(sender, ids, currentUser);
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
        var currentUser = Substitute.For<ICurrentUser>();
        var adminId = Guid.NewGuid();
        ids.TryDecrypt("admin-token").Returns(adminId);
        var contactId = Guid.NewGuid();
        ids.TryDecrypt("party-token").Returns(contactId);
        sender
            .Send(Arg.Any<UpdateContactCommand>(), Arg.Any<CancellationToken>())
            .Returns(Core.Application.Common.Result.Success());

        var controller = CreateController(sender, ids, currentUser);
        var result = await controller.Update(
            "party-token",
            new UpdateContactRequest
            {
                Type = ContactType.Organization,
                DisplayName = "Mina Sports",
                LinkedUserId = "admin-token",
            }
        );

        Assert.IsType<NoContentResult>(result);
        await sender
            .Received(1)
            .Send(
                Arg.Is<UpdateContactCommand>(command =>
                    command.Id == contactId
                    && command.LinkedUserId == adminId
                    && command.LinkedCustomerAccountId == null
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LegacyCreate_requires_the_matching_typed_create_permission()
    {
        var sender = Substitute.For<ISender>();
        var ids = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("person-profiles.create").Returns(false);

        var result = await CreateController(sender, ids, currentUser)
            .Create(new CreateContactRequest { Type = ContactType.Person, DisplayName = "Mina" });

        Assert.IsType<ForbidResult>(result);
        Assert.Empty(sender.ReceivedCalls());
    }

    [Fact]
    public async Task LegacyCreate_rejects_missing_type_instead_of_defaulting_to_person()
    {
        var sender = Substitute.For<ISender>();
        var currentUser = Substitute.For<ICurrentUser>();

        var result = await CreateController(
                sender,
                Substitute.For<IIdEncryptionService>(),
                currentUser
            )
            .Create(new CreateContactRequest { DisplayName = "Mina" });

        var error = Assert.IsType<ObjectResult>(result);
        Assert.Equal(422, error.StatusCode);
        await sender
            .DidNotReceive()
            .Send(Arg.Any<CreateContactCommand>(), Arg.Any<CancellationToken>());
        currentUser.DidNotReceive().HasPermission(Arg.Any<string>());
    }

    [Fact]
    public async Task LegacyCreate_rejects_unsupported_type_without_dispatch()
    {
        var sender = Substitute.For<ISender>();
        var currentUser = Substitute.For<ICurrentUser>();

        var result = await CreateController(
                sender,
                Substitute.For<IIdEncryptionService>(),
                currentUser
            )
            .Create(new CreateContactRequest { Type = (ContactType)42, DisplayName = "Mina" });

        var error = Assert.IsType<ObjectResult>(result);
        Assert.Equal(422, error.StatusCode);
        await sender
            .DidNotReceive()
            .Send(Arg.Any<CreateContactCommand>(), Arg.Any<CancellationToken>());
        currentUser.DidNotReceive().HasPermission(Arg.Any<string>());
    }

    private static ContactsController CreateController(
        ISender sender,
        IIdEncryptionService ids,
        ICurrentUser currentUser
    )
    {
        return new ContactsController(sender, ids, currentUser)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
    }
}
