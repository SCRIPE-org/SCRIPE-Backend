using Contacts.Application.Abstractions;
using Contacts.Application.Services;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Contacts.Application.Tests.Services;

public sealed class PersonProfileLookupProviderTests
{
    private static readonly Guid Tenant = Guid.NewGuid();
    private readonly IContactEntityLookupReader _reader =
        Substitute.For<IContactEntityLookupReader>();
    private readonly IRestrictedFieldsResolver _fls = Substitute.For<IRestrictedFieldsResolver>();

    private PersonProfileLookupProvider Create() => new(_reader, _fls);

    [Fact]
    public void Declares_only_the_capabilities_implemented_by_its_query_adapter()
    {
        var provider = Create();
        Assert.Equal([PersonProfileLookupProvider.ContactPersonKey], provider.HandledKeys);
        Assert.True(provider.EnforcesScopeInSearchQuery);
        Assert.True(provider.EnforcesFieldVisibilityForResolution);
    }

    [Fact]
    public async Task Search_passes_registry_scope_and_person_and_contact_field_visibility()
    {
        _fls.GetRestrictedFieldsAsync("contacts", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["DisplayName"], StringComparer.OrdinalIgnoreCase));
        _fls.GetRestrictedFieldsAsync("person-profiles", Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(["FullName", "IsMinor"], StringComparer.OrdinalIgnoreCase)
            );
        var request = new EntityLookupRequest(
            PersonProfileLookupProvider.ContactPersonKey,
            "Sara",
            2,
            15
        );
        var scope = EntityLookupScope.ForTenants([Tenant, Guid.NewGuid()]);

        await Create().SearchAsync(request, scope, default);

        await _reader
            .Received(1)
            .SearchAsync(
                ContactType.Person,
                request,
                scope,
                Arg.Is<ContactLookupFieldVisibility>(visibility =>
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
        _fls.GetRestrictedFieldsAsync("contacts", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        _fls.GetRestrictedFieldsAsync("person-profiles", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        var id = Guid.NewGuid();
        var scope = EntityLookupScope.ForTenants([Tenant]);

        await Create().ResolveAsync(PersonProfileLookupProvider.ContactPersonKey, id, scope, default);

        await _reader
            .Received(1)
            .ResolveAsync(
                ContactType.Person,
                id,
                scope,
                Arg.Is<ContactLookupFieldVisibility>(visibility =>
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
            new("contacts.organization", null, 1, 20),
            EntityLookupScope.ForTenants([Tenant]),
            default
        );
        Assert.Empty(result.Items);
        Assert.Null(
            await provider.ResolveAsync(
                "contacts.organization",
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
