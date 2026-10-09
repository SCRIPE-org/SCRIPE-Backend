using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Application.Tests.Commands;

public sealed class PartyTenantOwnershipTests
{
    [Fact]
    public void Party_TenantStampingCanInitializeOwnershipButCannotTransferIt()
    {
        var originalTenantId = Guid.NewGuid();
        var attemptedTenantId = Guid.NewGuid();
        ITenantAwareEntity entity = new Party { Type = PartyType.Person };

        entity.TenantId = originalTenantId;
        entity.TenantId = attemptedTenantId;

        Assert.Equal(originalTenantId, entity.TenantId);
    }

    [Fact]
    public void PersonProfile_TenantStampingCanInitializeOwnershipButCannotTransferIt()
    {
        var originalTenantId = Guid.NewGuid();
        var attemptedTenantId = Guid.NewGuid();
        ITenantAwareEntity entity = new PartyPerson();

        entity.TenantId = originalTenantId;
        entity.TenantId = attemptedTenantId;

        Assert.Equal(originalTenantId, entity.TenantId);
    }

    [Fact]
    public void OrganizationProfile_TenantStampingCanInitializeOwnershipButCannotTransferIt()
    {
        var originalTenantId = Guid.NewGuid();
        var attemptedTenantId = Guid.NewGuid();
        ITenantAwareEntity entity = new PartyOrganization();

        entity.TenantId = originalTenantId;
        entity.TenantId = attemptedTenantId;

        Assert.Equal(originalTenantId, entity.TenantId);
    }
}
