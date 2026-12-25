using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Contacts.Application.DTOs;
using Contacts.Application.Queries;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

public sealed class PartyProfileAuthorizationRefusalTests
{
    [Fact]
    [AuthorizationRefusal(
        typeof(GetPartyProfileByIdQueryHandler),
        "person-profiles.view scoped to the Party tenant is required before reading a Person profile"
    )]
    public async Task PersonProfile_ShouldRefuse_WhenTypedTenantPermissionIsMissing()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithPermissions("contacts.view", "organization-profiles.view");
        var parties = PartyRepositoryFor(partyId, tenantId);
        var people = Substitute.For<IPartyPersonRepository>();
        var handler = CreateHandler(caller, parties, people);

        var result = await handler.Handle(
            new GetPartyProfileByIdQuery(partyId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await people
            .DidNotReceive()
            .GetByPartyIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PersonProfile_ShouldPassTypedPermissionGate_WhenPermissionIsGranted()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithPermissions("contacts.view", "person-profiles.view");
        var parties = PartyRepositoryFor(partyId, tenantId);
        var people = Substitute.For<IPartyPersonRepository>();
        var handler = CreateHandler(caller, parties, people);

        var result = await handler.Handle(
            new GetPartyProfileByIdQuery(partyId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await people.Received(1).GetByPartyIdAsync(partyId, Arg.Any<CancellationToken>());
    }

    private static IPartyRepository PartyRepositoryFor(Guid partyId, Guid tenantId)
    {
        var parties = Substitute.For<IPartyRepository>();
        parties
            .GetByIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(
                new Party
                {
                    Id = partyId,
                    TenantId = tenantId,
                    Type = PartyType.Person,
                    DisplayName = "Test person",
                }
            );
        return parties;
    }

    private static GetPartyProfileByIdQueryHandler CreateHandler(
        ICurrentUser caller,
        IPartyRepository parties,
        IPartyPersonRepository people
    )
    {
        var restrictions = Substitute.For<IRestrictedFieldsResolver>();
        restrictions
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        return new(
            parties,
            people,
            Substitute.For<IPartyOrganizationRepository>(),
            new FakeIdEncryptionService(),
            caller,
            restrictions,
            new PassthroughLocalizer()
        );
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(PartiesController),
        "PartiesController.Create dispatches to typed person-profiles.create / organization-profiles.create permission and returns Forbid when missing"
    )]
    public async Task PartiesController_Create_ShouldForbid_WhenTypedPartyCreatePermissionIsMissing()
    {
        var sender = Substitute.For<ISender>();
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(Guid.NewGuid())
            .WithPermissions("contacts.create");
        var controller = new PartiesController(sender, new FakeIdEncryptionService(), caller)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var personForbid = await controller.Create(
            new CreatePartyRequest { Type = PartyType.Person, DisplayName = "Jane Doe" },
            CancellationToken.None
        );
        var orgForbid = await controller.Create(
            new CreatePartyRequest { Type = PartyType.Organization, DisplayName = "Acme Corp" },
            CancellationToken.None
        );

        personForbid.Should().BeOfType<ForbidResult>();
        orgForbid.Should().BeOfType<ForbidResult>();
        sender.ReceivedCalls().Should().BeEmpty();
    }
}
