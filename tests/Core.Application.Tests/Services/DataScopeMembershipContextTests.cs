using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Services;
using NSubstitute;

namespace Core.Application.Tests.Services;

public sealed class DataScopeMembershipContextTests
{
    [Fact]
    public async Task GetAccessibleTenantIdsAsync_InMembershipMode_ExcludesDescendantTenants()
    {
        var memberTenantId = Guid.NewGuid();
        var childTenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.ContextTenantId.Returns(memberTenantId);
        currentUser.IsMembershipContext.Returns(true);
        currentUser.IncludeChildTenants.Returns(false);
        currentUser.HasPermissionForTenant("crm.leads.view", memberTenantId).Returns(true);

        var hierarchyService = Substitute.For<ITenantHierarchyService>();
        hierarchyService
            .GetDescendantIdsAsync(memberTenantId, Arg.Any<CancellationToken>())
            .Returns(new[] { childTenantId });

        var service = new DataScopeService(currentUser, hierarchyService);

        var tenantIds = await service.GetAccessibleTenantIdsAsync("crm.leads.view");

        tenantIds.Should().BeEquivalentTo([memberTenantId]);
        await hierarchyService
            .DidNotReceive()
            .GetDescendantIdsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetAccessibleTenantIdsAsync_InDrillDownMode_IncludesDescendantTenants()
    {
        var drilledTenantId = Guid.NewGuid();
        var childTenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.ContextTenantId.Returns(drilledTenantId);
        currentUser.IsMembershipContext.Returns(false);
        currentUser.HasPermissionForTenant("crm.leads.view", drilledTenantId).Returns(true);

        var hierarchyService = Substitute.For<ITenantHierarchyService>();
        hierarchyService
            .GetDescendantIdsAsync(drilledTenantId, Arg.Any<CancellationToken>())
            .Returns(new[] { childTenantId });

        var service = new DataScopeService(currentUser, hierarchyService);

        var tenantIds = await service.GetAccessibleTenantIdsAsync("crm.leads.view");

        tenantIds.Should().BeEquivalentTo([drilledTenantId, childTenantId]);
        await hierarchyService
            .Received(1)
            .GetDescendantIdsAsync(drilledTenantId, Arg.Any<CancellationToken>());
    }
}
