using Contacts.Application.Abstractions;
using Contacts.Application.Services;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Localization;
using NSubstitute;

namespace Contacts.Application.Tests.Services;

public sealed class OrganizationProfileLookupProviderTests
{
    private readonly IContactEntityLookupReader _reader =
        Substitute.For<IContactEntityLookupReader>();
    private readonly IRestrictedFieldsResolver _fls = Substitute.For<IRestrictedFieldsResolver>();

    private OrganizationProfileLookupProvider Create() => new(_reader, _fls);

    [Fact]
    public void Declares_query_scope_and_resolution_projection_enforcement()
    {
        var provider = Create();
        Assert.True(provider.EnforcesScopeInSearchQuery);
        Assert.True(provider.EnforcesFieldVisibilityForResolution);
        Assert.Equal(
            [OrganizationProfileLookupProvider.ContactOrganizationKey],
            provider.HandledKeys
        );
    }

    [Fact]
    public async Task Search_passes_scope_and_FLS_without_enabling_tax_id_projection()
    {
        _fls.GetRestrictedFieldsAsync("contacts", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["DisplayName"], StringComparer.OrdinalIgnoreCase));
        _fls.GetRestrictedFieldsAsync("organization-profiles", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["TaxId"], StringComparer.OrdinalIgnoreCase));
        var request = new EntityLookupRequest(
            OrganizationProfileLookupProvider.ContactOrganizationKey,
            "North",
            1,
            20
        );
        var scope = EntityLookupScope.ForTenants([Guid.NewGuid()]);

        await Create().SearchAsync(request, scope, default);

        await _reader
            .Received(1)
            .SearchAsync(
                ContactType.Organization,
                request,
                scope,
                Arg.Is<ContactLookupFieldVisibility>(visibility =>
                    !visibility.DisplayName && visibility.LegalName && visibility.IsActive
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Resolve_passes_scope_and_only_visible_name_fields()
    {
        _fls.GetRestrictedFieldsAsync("contacts", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        _fls.GetRestrictedFieldsAsync("organization-profiles", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["LegalName"], StringComparer.OrdinalIgnoreCase));
        var id = Guid.NewGuid();
        var scope = EntityLookupScope.ForTenants([Guid.NewGuid()]);

        await Create()
            .ResolveAsync(
                OrganizationProfileLookupProvider.ContactOrganizationKey,
                id,
                scope,
                default
            );

        await _reader
            .Received(1)
            .ResolveAsync(
                ContactType.Organization,
                id,
                scope,
                Arg.Is<ContactLookupFieldVisibility>(visibility =>
                    visibility.DisplayName && !visibility.LegalName && visibility.IsActive
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Wrong_key_returns_no_row_without_reading_or_authorizing_another_type()
    {
        var provider = Create();
        Assert.Null(
            await provider.ResolveAsync(
                "contacts.person",
                Guid.NewGuid(),
                EntityLookupScope.ForTenants([Guid.NewGuid()]),
                default
            )
        );
        await _fls.DidNotReceive()
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _reader
            .DidNotReceiveWithAnyArgs()
            .ResolveAsync(default, default, default!, default!, default);
    }
}
