using Contacts.Application.Commands;
using Core.Application.Abstractions;
using Xunit;

namespace Contacts.Application.Tests.Commands;

public sealed class ContactsWriteFlsContractTests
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
            typeof(CreateOrganizationProfileCommand),
            typeof(UpdateOrganizationProfileCommand),
            typeof(CreatePersonProfileCommand),
            typeof(UpdatePersonProfileCommand),
            typeof(CreateContactRelationshipCommand),
            typeof(UpdateContactRelationshipCommand),
            typeof(CreateContactRoleCommand),
            typeof(UpdateContactRoleCommand),
        };

        var missingMarker = writeCommands
            .Where(command => !typeof(IBlanketRestrictedWrite).IsAssignableFrom(command))
            .Select(command => command.Name)
            .ToArray();

        Assert.Empty(missingMarker);
    }
}
