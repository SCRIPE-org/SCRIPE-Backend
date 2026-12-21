using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PartyKernel.Application.Commands;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Enums;

namespace API.UnitTests.PartyKernel;

public sealed class PartyLinkedIdTransportTests
{
    [Fact]
    public async Task Create_decrypts_linked_reference_tokens_before_dispatch()
    {
        var sender = Substitute.For<ISender>();
        var ids = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("party-people.create").Returns(true);
        var adminId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        ids.TryDecrypt("admin-token").Returns(adminId);
        var partyId = Guid.NewGuid();
        ids.TryDecrypt("party-token").Returns(partyId);
        ids.TryDecrypt("user-token").Returns(userId);
        sender
            .Send(Arg.Any<CreatePartyCommand>(), Arg.Any<CancellationToken>())
            .Returns(Core.Application.Common.Result.Success(Guid.NewGuid()));

        var ambient = new Core.Application.Idempotency.IdempotencyContext();
        ambient.SetIdempotencyKey("stable-create-key");
        using var _ = Core.Application.Idempotency.IdempotencyContext.BeginAmbientScope(ambient);

        var controller = CreateController(sender, ids, currentUser);
        var result = await controller.Create(
            new CreatePartyRequest
            {
                Type = PartyType.Person,
                DisplayName = "Mina",
                LinkedAdminId = "admin-token",
                LinkedCustomerAccountId = "user-token",
            }
        );

        Assert.IsType<CreatedAtActionResult>(result);
        await sender
            .Received(1)
            .Send(
                Arg.Is<CreatePartyCommand>(command =>
                    command.LinkedAdminId == adminId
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
        currentUser.HasPermission("party-people.create").Returns(true);
        var rawGuid = Guid.NewGuid().ToString();
        ids.TryDecrypt(rawGuid).Returns((Guid?)null);

        var controller = CreateController(sender, ids, currentUser);
        var result = await controller.Create(
            new CreatePartyRequest
            {
                Type = PartyType.Person,
                DisplayName = "Mina",
                LinkedAdminId = rawGuid,
            }
        );

        Assert.Equal(404, Assert.IsType<ObjectResult>(result).StatusCode);
        await sender
            .DidNotReceive()
            .Send(Arg.Any<CreatePartyCommand>(), Arg.Any<CancellationToken>());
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
            new UpdatePartyRequest
            {
                Type = PartyType.Person,
                DisplayName = "Mina",
                LinkedCustomerAccountId = rawGuid,
            }
        );

        Assert.Equal(404, Assert.IsType<ObjectResult>(result).StatusCode);
        await sender
            .DidNotReceive()
            .Send(Arg.Any<UpdatePartyCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_decrypts_linked_reference_tokens_before_dispatch()
    {
        var sender = Substitute.For<ISender>();
        var ids = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var adminId = Guid.NewGuid();
        ids.TryDecrypt("admin-token").Returns(adminId);
        var partyId = Guid.NewGuid();
        ids.TryDecrypt("party-token").Returns(partyId);
        sender
            .Send(Arg.Any<UpdatePartyCommand>(), Arg.Any<CancellationToken>())
            .Returns(Core.Application.Common.Result.Success());

        var controller = CreateController(sender, ids, currentUser);
        var result = await controller.Update(
            "party-token",
            new UpdatePartyRequest
            {
                Type = PartyType.Organization,
                DisplayName = "Mina Sports",
                LinkedAdminId = "admin-token",
            }
        );

        Assert.IsType<NoContentResult>(result);
        await sender
            .Received(1)
            .Send(
                Arg.Is<UpdatePartyCommand>(command =>
                    command.Id == partyId
                    && command.LinkedAdminId == adminId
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
        currentUser.HasPermission("party-people.create").Returns(false);

        var result = await CreateController(sender, ids, currentUser)
            .Create(new CreatePartyRequest { Type = PartyType.Person, DisplayName = "Mina" });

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
            .Create(new CreatePartyRequest { DisplayName = "Mina" });

        var error = Assert.IsType<ObjectResult>(result);
        Assert.Equal(422, error.StatusCode);
        await sender
            .DidNotReceive()
            .Send(Arg.Any<CreatePartyCommand>(), Arg.Any<CancellationToken>());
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
            .Create(new CreatePartyRequest { Type = (PartyType)42, DisplayName = "Mina" });

        var error = Assert.IsType<ObjectResult>(result);
        Assert.Equal(422, error.StatusCode);
        await sender
            .DidNotReceive()
            .Send(Arg.Any<CreatePartyCommand>(), Arg.Any<CancellationToken>());
        currentUser.DidNotReceive().HasPermission(Arg.Any<string>());
    }

    private static PartiesController CreateController(
        ISender sender,
        IIdEncryptionService ids,
        ICurrentUser currentUser
    )
    {
        return new PartiesController(sender, ids, currentUser)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
    }
}
