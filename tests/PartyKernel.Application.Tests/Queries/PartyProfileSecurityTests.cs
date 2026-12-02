using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Queries;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Queries;

public sealed class PartyProfileSecurityTests
{
    [Fact]
    public async Task Profile_read_requires_an_authenticated_tenant_before_repository_access()
    {
        var parties = Substitute.For<IPartyRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        var handler = CreateHandler(
            parties,
            currentUser,
            Substitute.For<IPartyPersonRepository>(),
            EmptyRestrictions()
        );

        var result = await handler.Handle(new(Guid.NewGuid()), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.NotAuthenticated, result.Error.Code);
        await parties.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Person_profile_requires_typed_view_permission()
    {
        var tenant = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var currentUser = User(tenant);
        currentUser.HasPermissionForTenant("party-people.view", tenant).Returns(false);
        var parties = Substitute.For<IPartyRepository>();
        parties
            .GetByIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(
                new Party
                {
                    Id = partyId,
                    TenantId = tenant,
                    Type = PartyType.Person,
                    DisplayName = "Mariam",
                }
            );
        var people = Substitute.For<IPartyPersonRepository>();
        var handler = CreateHandler(parties, currentUser, people, EmptyRestrictions(), partyId);

        var result = await handler.Handle(new(partyId), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Forbidden, result.Error.Code);
        await people
            .DidNotReceive()
            .GetByPartyIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Profile_masks_restricted_full_name_and_duplicate_display_name_alias()
    {
        var tenant = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var currentUser = User(tenant);
        currentUser.HasPermissionForTenant("party-people.view", tenant).Returns(true);
        var parties = Substitute.For<IPartyRepository>();
        parties
            .GetByIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(
                new Party
                {
                    Id = partyId,
                    TenantId = tenant,
                    Type = PartyType.Person,
                    DisplayName = "Mariam",
                    CreatedAt = DateTime.UtcNow,
                    ModifiedAt = DateTime.UtcNow,
                }
            );
        var people = Substitute.For<IPartyPersonRepository>();
        people
            .GetByPartyIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(
                new PartyPerson
                {
                    PartyId = partyId,
                    TenantId = tenant,
                    FullName = "Mariam",
                }
            );
        var restrictions = EmptyRestrictions();
        restrictions
            .GetRestrictedFieldsAsync("party-people", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new HashSet<string>(["FullName"], StringComparer.OrdinalIgnoreCase))
            );
        var handler = CreateHandler(parties, currentUser, people, restrictions, partyId);

        var result = await handler.Handle(new(partyId), default);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.FullName);
        Assert.Null(result.Value.DisplayName);
        Assert.Equal("party-token", result.Value.Id);
        Assert.NotEqual(default, result.Value.CreatedAt);
        Assert.NotNull(result.Value.ModifiedAt);
    }

    private static ICurrentUser User(Guid tenant)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenant);
        return currentUser;
    }

    private static IRestrictedFieldsResolver EmptyRestrictions()
    {
        var restrictions = Substitute.For<IRestrictedFieldsResolver>();
        restrictions
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        return restrictions;
    }

    private static GetPartyProfileByIdQueryHandler CreateHandler(
        IPartyRepository parties,
        ICurrentUser currentUser,
        IPartyPersonRepository people,
        IRestrictedFieldsResolver restrictions,
        Guid partyId = default
    )
    {
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("party-token").Returns(partyId == Guid.Empty ? Guid.NewGuid() : partyId);
        ids.Encrypt(Arg.Any<Guid>()).Returns("party-token");
        return new GetPartyProfileByIdQueryHandler(
            parties,
            people,
            Substitute.For<IPartyOrganizationRepository>(),
            ids,
            currentUser,
            restrictions,
            Substitute.For<ILocalizer>()
        );
    }
}
