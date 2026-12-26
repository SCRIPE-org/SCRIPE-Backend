using Core.Application.Caching;
using Contacts.Application.Commands;
using Contacts.Application.Queries;

namespace Contacts.Application.Tests.Queries;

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
        var command = new DeleteContactCommand(Guid.NewGuid());

        Assert.Contains("Contacts:", command.CachePrefixesToInvalidate);
        Assert.Contains("ContactPoints:", command.CachePrefixesToInvalidate);
        Assert.Contains("PersonProfiles:", command.CachePrefixesToInvalidate);
        Assert.Contains("OrganizationProfiles:", command.CachePrefixesToInvalidate);
    }
}
