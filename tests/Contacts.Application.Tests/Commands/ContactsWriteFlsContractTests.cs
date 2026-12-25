using Core.Application.Abstractions;
using Contacts.Application.Commands;
using Xunit;

namespace Contacts.Application.Tests.Commands;

public sealed class PartyKernelWriteFlsContractTests
{
    [Fact]
    public void Atomic_organization_create_uses_the_endpoint_fls_resource()
    {
        var command = new CreateOrganizationCommand("Example LLC", null, "idempotency-key");

        Assert.Equal("organization-profiles", command.RestrictableResource);
    }

    [Fact]
    public void Every_create_and_full_replacement_command_uses_fail_closed_fls_enforcement()
    {
        var writeCommands = new[]
        {
            typeof(CreateContactPointCommand),
            typeof(UpdateContactPointCommand),
            typeof(CreateMergeCandidateCommand),
            typeof(UpdateMergeCandidateCommand),
            typeof(CreateContactCommand),
            typeof(UpdateContactCommand),
            typeof(CreateOrganizationCommand),
            typeof(CreatePersonCommand),
            typeof(CreatePartyOrganizationCommand),
            typeof(UpdatePartyOrganizationCommand),
            typeof(CreatePartyPersonCommand),
            typeof(UpdatePartyPersonCommand),
            typeof(CreatePartyRelationshipCommand),
            typeof(UpdatePartyRelationshipCommand),
            typeof(CreatePartyRoleCommand),
            typeof(UpdatePartyRoleCommand),
        };

        var missingMarker = writeCommands
            .Where(command => !typeof(IBlanketRestrictedWrite).IsAssignableFrom(command))
            .Select(command => command.Name)
            .ToArray();

        Assert.Empty(missingMarker);
    }
}
