using Core.Application.Caching;
using PartyKernel.Application.Commands;
using PartyKernel.Application.Queries;

namespace PartyKernel.Application.Tests.Queries;

public sealed class PartyIdentityCacheContractTests
{
    [Fact]
    public void Profile_read_rechecks_authorization_and_field_restrictions_on_every_request()
    {
        Assert.False(typeof(ICacheable).IsAssignableFrom(typeof(GetPartyProfileByIdQuery)));
    }

    [Fact]
    public void Root_soft_delete_invalidates_root_contact_and_subtype_details()
    {
        var command = new DeletePartyCommand(Guid.NewGuid());

        Assert.Contains("Parties:", command.CachePrefixesToInvalidate);
        Assert.Contains("ContactPoints:", command.CachePrefixesToInvalidate);
        Assert.Contains("PartyPeople:", command.CachePrefixesToInvalidate);
        Assert.Contains("PartyOrganizations:", command.CachePrefixesToInvalidate);
    }
}
