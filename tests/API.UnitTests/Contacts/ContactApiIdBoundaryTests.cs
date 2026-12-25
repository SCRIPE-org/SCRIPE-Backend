using System.Text.Json;
using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using NSubstitute;
using Contacts.Application.Commands;
using Contacts.Application.DTOs;
using Contacts.Application.Queries;
using Contacts.Domain.Enums;

namespace API.UnitTests.Contacts;

public sealed class PartyApiIdBoundaryTests
{
    private readonly IdEncryptionService _ids = new(Options.Create(new IdEncryptionOptions()));

    public static TheoryData<string, string> InvalidRoutes()
    {
        var data = new TheoryData<string, string>();
        foreach (
            var action in new[]
            {
                "party-read",
                "profile-read",
                "person-read",
                "organization-read",
                "party-update",
                "person-update",
                "organization-update",
                "party-delete",
                "person-delete",
                "organization-delete",
            }
        )
        foreach (var token in new[] { "malformed", "", "undefined", Guid.NewGuid().ToString() })
            data.Add(action, token);
        return data;
    }

    [Theory]
    [MemberData(nameof(InvalidRoutes))]
    public async Task Route_rejects_malformed_and_raw_guid_before_dispatch(
        string action,
        string token
    )
    {
        var sender = Substitute.For<ISender>();
        var result = await Invoke(sender, action, token);

        Assert.Equal(404, Assert.IsType<ObjectResult>(result).StatusCode);
        Assert.Empty(sender.ReceivedCalls());
    }

    [Theory]
    [InlineData("party-read")]
    [InlineData("profile-read")]
    [InlineData("person-read")]
    [InlineData("organization-read")]
    [InlineData("party-update")]
    [InlineData("person-update")]
    [InlineData("organization-update")]
    [InlineData("party-delete")]
    [InlineData("person-delete")]
    [InlineData("organization-delete")]
    public async Task Route_dispatches_internal_guid_and_preserves_encrypted_dto(string action)
    {
        var sender = Substitute.For<ISender>();
        var id = Guid.NewGuid();
        var token = _ids.Encrypt(id);
        sender
            .Send(Arg.Any<GetContactByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new ContactResponse(token, "Person", "Name", null, null, DateTime.UtcNow, null)
                )
            );
        sender
            .Send(Arg.Any<GetPartyProfileByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(new PartyProfileResponse(token, "Person", "Name", "Name", null))
            );
        sender
            .Send(Arg.Any<GetPartyPersonByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new PartyPersonResponse(
                        token,
                        token,
                        "Name",
                        null,
                        null,
                        false,
                        DateTime.UtcNow,
                        null
                    )
                )
            );
        sender
            .Send(Arg.Any<GetPartyOrganizationByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new PartyOrganizationResponse(token, token, "Name", null, DateTime.UtcNow, null)
                )
            );
        sender
            .Send(Arg.Any<UpdateContactCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        sender
            .Send(Arg.Any<UpdatePartyPersonCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        sender
            .Send(Arg.Any<UpdatePartyOrganizationCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        sender
            .Send(Arg.Any<DeleteContactCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        sender
            .Send(Arg.Any<DeletePartyPersonCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        sender
            .Send(Arg.Any<DeletePartyOrganizationCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var result = await Invoke(sender, action, token);

        var call = Assert.Single(sender.ReceivedCalls());
        var request = call.GetArguments()[0]!;
        Assert.Equal(
            id,
            Assert.IsType<Guid>(request.GetType().GetProperty("Id")!.GetValue(request))
        );
        if (result is OkObjectResult ok)
            Assert.Equal(token, ok.Value!.GetType().GetProperty("Id")!.GetValue(ok.Value));
        else
            Assert.IsType<NoContentResult>(result);
    }

    [Theory]
    [InlineData("party")]
    [InlineData("person")]
    [InlineData("organization")]
    [InlineData("person-profile")]
    [InlineData("organization-profile")]
    public async Task Create_encrypts_internal_result_once_for_body_location_and_replay(string kind)
    {
        var sender = Substitute.For<ISender>();
        var id = Guid.NewGuid();
        sender
            .Send(Arg.Any<CreateContactCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(id));
        sender
            .Send(Arg.Any<CreatePersonCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(id));
        sender
            .Send(Arg.Any<CreateOrganizationCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(id));
        sender
            .Send(Arg.Any<CreatePartyPersonCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(id));
        sender
            .Send(Arg.Any<CreatePartyOrganizationCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(id));

        var first = Assert.IsType<CreatedAtActionResult>(await Create(sender, kind));
        var replay = Assert.IsType<CreatedAtActionResult>(await Create(sender, kind));
        var token = JsonSerializer.SerializeToElement(first.Value).GetProperty("id").GetString();

        Assert.Equal(_ids.Encrypt(id), token);
        Assert.Equal(id, _ids.TryDecrypt(token!));
        Assert.Equal(token, first.RouteValues!["id"]);
        Assert.Equal(
            token,
            JsonSerializer.SerializeToElement(replay.Value).GetProperty("id").GetString()
        );
        Assert.NotEqual(id.ToString(), token);
    }

    private Task<IActionResult> Invoke(ISender sender, string action, string token)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        var party = new ContactsController(sender, _ids, currentUser);
        var people = new PartyPeopleController(sender, _ids);
        var organizations = new PartyOrganizationsController(sender, _ids);
        var partyToken = _ids.Encrypt(Guid.NewGuid());
        return action switch
        {
            "party-read" => party.GetById(token),
            "profile-read" => party.GetProfile(token),
            "person-read" => people.GetById(token),
            "organization-read" => organizations.GetById(token),
            "party-update" => party.Update(
                token,
                new UpdateContactRequest { Type = ContactType.Person, DisplayName = "Name" }
            ),
            "person-update" => people.Update(
                token,
                new UpdatePartyPersonRequest
                {
                    ContactId = partyToken,
                    FirstName = "Name",
                    LastName = "Name",
                }
            ),
            "organization-update" => organizations.Update(
                token,
                new UpdatePartyOrganizationRequest { ContactId = partyToken, LegalName = "Name" }
            ),
            "party-delete" => party.Delete(token),
            "person-delete" => people.Delete(token),
            "organization-delete" => organizations.Delete(token),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
    }

    private Task<IActionResult> Create(ISender sender, string kind) =>
        kind switch
        {
            "party" => CreateLegacyParty(sender),
            "person" => new ContactsController(
                sender,
                _ids,
                Substitute.For<ICurrentUser>()
            ).CreatePerson(new CreatePersonRequest { FullName = "Name" }),
            "organization" => new ContactsController(
                sender,
                _ids,
                Substitute.For<ICurrentUser>()
            ).CreateOrganization(new CreateOrganizationRequest { LegalName = "Name" }),
            "person-profile" => new PartyPeopleController(sender, _ids).Create(
                new CreatePartyPersonRequest
                {
                    ContactId = _ids.Encrypt(Guid.NewGuid()),
                    FirstName = "Name",
                    LastName = "Name",
                }
            ),
            "organization-profile" => new PartyOrganizationsController(sender, _ids).Create(
                new CreatePartyOrganizationRequest
                {
                    ContactId = _ids.Encrypt(Guid.NewGuid()),
                    LegalName = "Name",
                }
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

    private Task<IActionResult> CreateLegacyParty(ISender sender)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("person-profiles.create").Returns(true);
        var controller = new ContactsController(sender, _ids, currentUser)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext(),
            },
        };
        return controller.Create(
            new CreateContactRequest { Type = ContactType.Person, DisplayName = "Name" }
        );
    }
}
