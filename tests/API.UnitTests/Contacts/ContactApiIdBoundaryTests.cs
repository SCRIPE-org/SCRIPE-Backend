using System.Text.Json;
using API.Controllers.Contacts;
using AstraFlow.Mediator;
using Contacts.Application.Commands;
using Contacts.Application.DTOs;
using Contacts.Application.Queries;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace API.UnitTests.Contacts;

public sealed class ContactApiIdBoundaryTests
{
    private readonly IdEncryptionService _ids = new(Options.Create(new IdEncryptionOptions()));

    [Theory]
    [InlineData("contact-read")]
    [InlineData("profile-read")]
    [InlineData("person-read")]
    [InlineData("organization-read")]
    [InlineData("contact-update")]
    [InlineData("person-update")]
    [InlineData("organization-update")]
    [InlineData("contact-delete")]
    [InlineData("person-delete")]
    [InlineData("organization-delete")]
    public async Task Route_dispatches_internal_guid_and_preserves_encrypted_dto(string action)
    {
        var innerCalls = new List<object>();
        var id = Guid.NewGuid();
        var token = _ids.Encrypt(id);
        var sender = CreateForwardingSender(innerCalls, id, isReplay: false);

        var result = await Invoke(sender, action, id);

        var request = Assert.Single(innerCalls);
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
    [InlineData("person")]
    [InlineData("organization")]
    [InlineData("person-profile")]
    [InlineData("organization-profile")]
    public async Task Create_encrypts_internal_result_once_for_body_location_and_replay(string kind)
    {
        var id = Guid.NewGuid();
        var firstCalls = new List<object>();
        var replayCalls = new List<object>();
        var firstSender = CreateForwardingSender(firstCalls, id, isReplay: false);
        var replaySender = CreateForwardingSender(replayCalls, id, isReplay: true);

        var first = Assert.IsType<CreatedAtActionResult>(await Create(firstSender, kind));
        var token = JsonSerializer.SerializeToElement(first.Value).GetProperty("id").GetString();

        Assert.Equal(_ids.Encrypt(id), token);
        Assert.Equal(id, _ids.TryDecrypt(token!));
        Assert.Equal(token, first.RouteValues!["id"]);
        Assert.NotEqual(id.ToString(), token);
        Assert.Single(firstCalls);

        var replayResult = await Create(replaySender, kind);
        var replayValue = kind is "person" or "organization"
            ? Assert.IsType<OkObjectResult>(replayResult).Value
            : Assert.IsType<CreatedAtActionResult>(replayResult).Value;
        Assert.Equal(
            token,
            JsonSerializer.SerializeToElement(replayValue).GetProperty("id").GetString()
        );
        Assert.Single(replayCalls);
    }

    [Theory]
    [InlineData("person-profile")]
    [InlineData("organization-profile")]
    public async Task Create_rejects_malformed_raw_and_oversized_contact_id_before_inner_dispatch(
        string kind
    )
    {
        foreach (
            var bad in new[] { "malformed", "", Guid.NewGuid().ToString(), new string('A', 129) }
        )
        {
            var innerCalls = new List<object>();
            var sender = CreateForwardingSender(innerCalls, Guid.NewGuid(), isReplay: false);
            var controllerResult = kind switch
            {
                "person-profile" => await new PersonProfilesController(sender).Create(
                    new CreatePersonProfileRequest
                    {
                        ContactId = bad,
                        FirstName = "Name",
                        LastName = "Name",
                    }
                ),
                "organization-profile" => await new OrganizationProfilesController(sender).Create(
                    new CreateOrganizationProfileRequest { ContactId = bad, LegalName = "Name" }
                ),
                _ => throw new ArgumentOutOfRangeException(nameof(kind)),
            };

            Assert.Equal(404, Assert.IsType<ObjectResult>(controllerResult).StatusCode);
            Assert.Empty(innerCalls);
        }
    }

    private ISender CreateForwardingSender(List<object> innerCalls, Guid id, bool isReplay)
    {
        var token = _ids.Encrypt(id);
        var sender = Substitute.For<ISender>();
        Result<Guid> CreateResult() => isReplay ? Result.Replay(id) : Result.Success(id);

        sender
            .Send(Arg.Any<OrganizationCreateWireCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                new OrganizationCreateWireCommandHandler(sender, _ids).Handle(
                    ci.Arg<OrganizationCreateWireCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );
        sender
            .Send(Arg.Any<PersonCreateWireCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                new PersonCreateWireCommandHandler(sender, _ids).Handle(
                    ci.Arg<PersonCreateWireCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );
        sender
            .Send(Arg.Any<ContactUpdateWireCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                new ContactUpdateWireCommandHandler(sender, _ids).Handle(
                    ci.Arg<ContactUpdateWireCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );
        sender
            .Send(Arg.Any<PersonProfileCreateWireCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                new PersonProfileCreateWireCommandHandler(sender, _ids).Handle(
                    ci.Arg<PersonProfileCreateWireCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );
        sender
            .Send(Arg.Any<PersonProfileUpdateWireCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                new PersonProfileUpdateWireCommandHandler(sender, _ids).Handle(
                    ci.Arg<PersonProfileUpdateWireCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );
        sender
            .Send(Arg.Any<OrganizationProfileCreateWireCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                new OrganizationProfileCreateWireCommandHandler(sender, _ids).Handle(
                    ci.Arg<OrganizationProfileCreateWireCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );
        sender
            .Send(Arg.Any<OrganizationProfileUpdateWireCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                new OrganizationProfileUpdateWireCommandHandler(sender, _ids).Handle(
                    ci.Arg<OrganizationProfileUpdateWireCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );

        sender
            .Send(Arg.Any<GetContactByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<GetContactByIdQuery>());
                return Result.Success(
                    new ContactResponse(token, "Person", "Name", null, null, DateTime.UtcNow, null)
                );
            });
        sender
            .Send(Arg.Any<GetContactProfileByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<GetContactProfileByIdQuery>());
                return Result.Success(
                    new ContactProfileResponse(token, "Person", "Name", "Name", null)
                );
            });
        sender
            .Send(Arg.Any<GetPersonProfileByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<GetPersonProfileByIdQuery>());
                return Result.Success(
                    new PersonProfileResponse(
                        token,
                        token,
                        "Name",
                        null,
                        null,
                        false,
                        DateTime.UtcNow,
                        null
                    )
                );
            });
        sender
            .Send(Arg.Any<GetOrganizationProfileByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<GetOrganizationProfileByIdQuery>());
                return Result.Success(
                    new OrganizationProfileResponse(
                        token,
                        token,
                        "Name",
                        null,
                        DateTime.UtcNow,
                        null
                    )
                );
            });
        sender
            .Send(Arg.Any<CreatePersonCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<CreatePersonCommand>());
                return CreateResult();
            });
        sender
            .Send(Arg.Any<CreateOrganizationCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<CreateOrganizationCommand>());
                return CreateResult();
            });
        sender
            .Send(Arg.Any<CreatePersonProfileCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<CreatePersonProfileCommand>());
                return CreateResult();
            });
        sender
            .Send(Arg.Any<CreateOrganizationProfileCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<CreateOrganizationProfileCommand>());
                return CreateResult();
            });
        sender
            .Send(Arg.Any<UpdateContactCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<UpdateContactCommand>());
                return Result.Success();
            });
        sender
            .Send(Arg.Any<UpdatePersonProfileCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<UpdatePersonProfileCommand>());
                return Result.Success();
            });
        sender
            .Send(Arg.Any<UpdateOrganizationProfileCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<UpdateOrganizationProfileCommand>());
                return Result.Success();
            });
        sender
            .Send(Arg.Any<DeleteContactCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<DeleteContactCommand>());
                return Result.Success();
            });
        sender
            .Send(Arg.Any<DeletePersonProfileCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<DeletePersonProfileCommand>());
                return Result.Success();
            });
        sender
            .Send(Arg.Any<DeleteOrganizationProfileCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<DeleteOrganizationProfileCommand>());
                return Result.Success();
            });

        return sender;
    }

    private Task<IActionResult> Invoke(ISender sender, string action, Guid id)
    {
        var contact = WithHttpContext(new ContactsController(sender));
        var people = WithHttpContext(new PersonProfilesController(sender));
        var organizations = WithHttpContext(new OrganizationProfilesController(sender));
        var contactToken = _ids.Encrypt(Guid.NewGuid());
        return action switch
        {
            "contact-read" => contact.GetById(id),
            "profile-read" => contact.GetProfile(id),
            "person-read" => people.GetById(id),
            "organization-read" => organizations.GetById(id),
            "contact-update" => contact.Update(
                id,
                new UpdateContactRequest { Type = ContactType.Person, DisplayName = "Name" }
            ),
            "person-update" => people.Update(
                id,
                new UpdatePersonProfileRequest
                {
                    ContactId = contactToken,
                    FirstName = "Name",
                    LastName = "Name",
                }
            ),
            "organization-update" => organizations.Update(
                id,
                new UpdateOrganizationProfileRequest { ContactId = contactToken, LegalName = "Name" }
            ),
            "contact-delete" => contact.Delete(id),
            "person-delete" => people.Delete(id),
            "organization-delete" => organizations.Delete(id),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
    }

    private Task<IActionResult> Create(ISender sender, string kind) =>
        kind switch
        {
            "person" => WithHttpContext(new ContactsController(sender))
                .CreatePerson(new CreatePersonRequest { FullName = "Name" }),
            "organization" => WithHttpContext(new ContactsController(sender))
                .CreateOrganization(new CreateOrganizationRequest { LegalName = "Name" }),
            "person-profile" => WithHttpContext(new PersonProfilesController(sender))
                .Create(
                    new CreatePersonProfileRequest
                    {
                        ContactId = _ids.Encrypt(Guid.NewGuid()),
                        FirstName = "Name",
                        LastName = "Name",
                    }
                ),
            "organization-profile" => WithHttpContext(new OrganizationProfilesController(sender))
                .Create(
                    new CreateOrganizationProfileRequest
                    {
                        ContactId = _ids.Encrypt(Guid.NewGuid()),
                        LegalName = "Name",
                    }
                ),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

    private static TController WithHttpContext<TController>(TController controller)
        where TController : ControllerBase
    {
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext(),
        };
        return controller;
    }
}
