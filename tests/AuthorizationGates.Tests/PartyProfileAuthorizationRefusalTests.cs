using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.Queries;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

public sealed class PartyProfileAuthorizationRefusalTests
{
    [Fact]
    [AuthorizationRefusal(
        typeof(GetPartyProfileByIdQueryHandler),
        "party-people.view scoped to the Party tenant is required before reading a Person profile"
    )]
    public async Task PersonProfile_ShouldRefuse_WhenTypedTenantPermissionIsMissing()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithPermissions("parties.view", "party-organizations.view");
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
            .WithPermissions("parties.view", "party-people.view");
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
}
