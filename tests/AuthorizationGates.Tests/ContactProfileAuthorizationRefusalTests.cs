using API.Controllers.Contacts;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Contacts.Application.DTOs;
using Contacts.Application.Queries;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

public sealed class ContactProfileAuthorizationRefusalTests
{
    [Fact]
    [AuthorizationRefusal(
        typeof(GetContactProfileByIdQueryHandler),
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
        var people = Substitute.For<IPersonProfileRepository>();
        var handler = CreateHandler(caller, parties, people);

        var result = await handler.Handle(
            new GetContactProfileByIdQuery(partyId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await people
            .DidNotReceive()
            .GetByContactIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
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
        var people = Substitute.For<IPersonProfileRepository>();
        var handler = CreateHandler(caller, parties, people);

        var result = await handler.Handle(
            new GetContactProfileByIdQuery(partyId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await people.Received(1).GetByContactIdAsync(partyId, Arg.Any<CancellationToken>());
    }

    private static IContactRepository PartyRepositoryFor(Guid partyId, Guid tenantId)
    {
        var parties = Substitute.For<IContactRepository>();
        parties
            .GetByIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(
                new Contact
                {
                    Id = partyId,
                    TenantId = tenantId,
                    Type = ContactType.Person,
                    DisplayName = "Test person",
                }
            );
        return parties;
    }

    private static GetContactProfileByIdQueryHandler CreateHandler(
        ICurrentUser caller,
        IContactRepository parties,
        IPersonProfileRepository people
    )
    {
        var restrictions = Substitute.For<IRestrictedFieldsResolver>();
        restrictions
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        return new(
            parties,
            people,
            Substitute.For<IOrganizationProfileRepository>(),
            new FakeIdEncryptionService(),
            caller,
            restrictions,
            new PassthroughLocalizer()
        );
    }

    [Fact]
    public void ContactsController_ShouldRetireUntypedCreate_AndRequireTypedCreatePermissions()
    {
        typeof(ContactsController).GetMethod("Create").Should().BeNull();

        var personPerms = typeof(ContactsController)
            .GetMethod(nameof(ContactsController.CreatePerson))!
            .GetCustomAttributes(
                typeof(Core.Application.Authorization.PermissionRequiredAttribute),
                true
            )
            .Cast<Core.Application.Authorization.PermissionRequiredAttribute>()
            .Select(a => a.Permission)
            .ToArray();
        personPerms.Should().Contain("contacts.create").And.Contain("person-profiles.create");

        var orgPerms = typeof(ContactsController)
            .GetMethod(nameof(ContactsController.CreateOrganization))!
            .GetCustomAttributes(
                typeof(Core.Application.Authorization.PermissionRequiredAttribute),
                true
            )
            .Cast<Core.Application.Authorization.PermissionRequiredAttribute>()
            .Select(a => a.Permission)
            .ToArray();
        orgPerms.Should().Contain("contacts.create").And.Contain("organization-profiles.create");
    }
}
