using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Services;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Application.Tests.Services;

public sealed class PartyPersonLookupProviderTests
{
    private static readonly Guid Tenant = Guid.NewGuid();
    private readonly IPartyEntityLookupReader _reader = Substitute.For<IPartyEntityLookupReader>();
    private readonly IRestrictedFieldsResolver _fls = Substitute.For<IRestrictedFieldsResolver>();

    private PartyPersonLookupProvider Create() => new(_reader, _fls);

    [Fact]
    public void Declares_only_the_capabilities_implemented_by_its_query_adapter()
    {
        var provider = Create();
        Assert.Equal([PartyPersonLookupProvider.PartyPersonKey], provider.HandledKeys);
        Assert.True(provider.EnforcesScopeInSearchQuery);
        Assert.True(provider.EnforcesFieldVisibilityForResolution);
    }

    [Fact]
    public async Task Search_passes_registry_scope_and_person_and_party_field_visibility()
    {
        _fls.GetRestrictedFieldsAsync("parties", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["DisplayName"], StringComparer.OrdinalIgnoreCase));
        _fls.GetRestrictedFieldsAsync("party-people", Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(["FullName", "IsMinor"], StringComparer.OrdinalIgnoreCase)
            );
        var request = new EntityLookupRequest(
            PartyPersonLookupProvider.PartyPersonKey,
            "Sara",
            2,
            15
        );
        var scope = EntityLookupScope.ForTenants([Tenant, Guid.NewGuid()]);

        await Create().SearchAsync(request, scope, default);

        await _reader
            .Received(1)
            .SearchAsync(
                PartyType.Person,
                request,
                scope,
                Arg.Is<PartyLookupFieldVisibility>(visibility =>
                    !visibility.DisplayName
                    && !visibility.FullName
                    && visibility.FirstName
                    && visibility.LastName
                    && visibility.GivenName
                    && visibility.MiddleNames
                    && visibility.FamilyName
                    && visibility.IsActive
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Resolve_passes_the_same_visibility_contract_as_search()
    {
        _fls.GetRestrictedFieldsAsync("parties", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        _fls.GetRestrictedFieldsAsync("party-people", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        var id = Guid.NewGuid();
        var scope = EntityLookupScope.ForTenants([Tenant]);

        await Create().ResolveAsync(PartyPersonLookupProvider.PartyPersonKey, id, scope, default);

        await _reader
            .Received(1)
            .ResolveAsync(
                PartyType.Person,
                id,
                scope,
                Arg.Is<PartyLookupFieldVisibility>(visibility =>
                    visibility.DisplayName && visibility.FullName && visibility.IsActive
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Wrong_key_does_not_resolve_FLS_or_call_the_reader()
    {
        var provider = Create();
        var result = await provider.SearchAsync(
            new("party.organization", null, 1, 20),
            EntityLookupScope.ForTenants([Tenant]),
            default
        );
        Assert.Empty(result.Items);
        Assert.Null(
            await provider.ResolveAsync(
                "party.organization",
                Guid.NewGuid(),
                EntityLookupScope.ForTenants([Tenant]),
                default
            )
        );
        await _fls.DidNotReceive()
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _reader
            .DidNotReceiveWithAnyArgs()
            .SearchAsync(default, default!, default!, default!, default);
        await _reader
            .DidNotReceiveWithAnyArgs()
            .ResolveAsync(default, default, default!, default!, default);
    }
}
