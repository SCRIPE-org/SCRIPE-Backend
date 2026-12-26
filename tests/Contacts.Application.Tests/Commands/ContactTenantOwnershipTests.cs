using Core.Domain.Abstractions;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;

namespace Contacts.Application.Tests.Commands;

public sealed class PartyTenantOwnershipTests
{
    [Fact]
    public void Party_TenantStampingCanInitializeOwnershipButCannotTransferIt()
    {
        var originalTenantId = Guid.NewGuid();
        var attemptedTenantId = Guid.NewGuid();
        ITenantAwareEntity entity = new Contact { Type = ContactType.Person };

        entity.TenantId = originalTenantId;
        entity.TenantId = attemptedTenantId;

        Assert.Equal(originalTenantId, entity.TenantId);
    }

    [Fact]
    public void PersonProfile_TenantStampingCanInitializeOwnershipButCannotTransferIt()
    {
        var originalTenantId = Guid.NewGuid();
        var attemptedTenantId = Guid.NewGuid();
        ITenantAwareEntity entity = new PersonProfile();

        entity.TenantId = originalTenantId;
        entity.TenantId = attemptedTenantId;

        Assert.Equal(originalTenantId, entity.TenantId);
    }

    [Fact]
    public void OrganizationProfile_TenantStampingCanInitializeOwnershipButCannotTransferIt()
    {
        var originalTenantId = Guid.NewGuid();
        var attemptedTenantId = Guid.NewGuid();
        ITenantAwareEntity entity = new OrganizationProfile();

        entity.TenantId = originalTenantId;
        entity.TenantId = attemptedTenantId;

        Assert.Equal(originalTenantId, entity.TenantId);
    }
}
