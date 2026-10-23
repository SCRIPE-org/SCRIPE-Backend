using Core.Application.Abstractions;
using NSubstitute;
using PartyKernel.Application.Services;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Services;

public sealed class PartyOrganizationLookupProviderTests
{
    [Fact]
    public async Task Organization_lookup_uses_legal_name_without_returning_tax_id()
    {
        var tenant = Guid.NewGuid();
        var organization = new PartyOrganization
        {
            Id = Guid.NewGuid(),
            PartyId = Guid.NewGuid(),
            TenantId = tenant,
            LegalName = "Northstar Holdings LLC",
            TaxId = "sensitive-tax-id",
        };
        var repository = Substitute.For<IPartyOrganizationRepository>();
        repository.GetLookupPagedAsync(1, 20, null, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<PartyOrganization>)[organization], 1));

        var provider = new PartyOrganizationLookupProvider(repository);
        var result = await provider.SearchAsync(
            new EntityLookupRequest(PartyOrganizationLookupProvider.PartyOrganizationKey, null, 1, 20),
            EntityLookupScope.ForTenants([tenant]),
            default);

        var row = Assert.Single(result.Items);
        Assert.Equal(organization.Id, row.Item.Id);
        Assert.Equal("Northstar Holdings LLC", row.Item.DisplayName);
        Assert.Null(row.Item.Secondary);
        Assert.Equal(tenant, row.TenantId);
    }

    [Fact]
    public async Task Resolve_declines_other_entity_keys_without_querying_repository()
    {
        var repository = Substitute.For<IPartyOrganizationRepository>();
        var provider = new PartyOrganizationLookupProvider(repository);

        var result = await provider.ResolveAsync(
            "party.person", Guid.NewGuid(), EntityLookupScope.ForTenants([Guid.NewGuid()]), default);

        Assert.Null(result);
        await repository.DidNotReceive().GetLookupByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Organization_without_legal_name_uses_safe_label_without_exposing_internal_id()
    {
        var tenant = Guid.NewGuid();
        var organization = new PartyOrganization
        {
            Id = Guid.NewGuid(),
            PartyId = Guid.NewGuid(),
            TenantId = tenant,
            LegalName = " ",
        };
        var repository = Substitute.For<IPartyOrganizationRepository>();
        repository.GetLookupPagedAsync(1, 20, null, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<PartyOrganization>)[organization], 1));

        var provider = new PartyOrganizationLookupProvider(repository);
        var result = await provider.SearchAsync(
            new EntityLookupRequest(PartyOrganizationLookupProvider.PartyOrganizationKey, null, 1, 20),
            EntityLookupScope.ForTenants([tenant]),
            default);

        var label = Assert.Single(result.Items).Item.DisplayName;
        Assert.Equal("Unnamed organization", label);
        Assert.DoesNotContain(organization.Id.ToString(), label, StringComparison.Ordinal);
    }
}
