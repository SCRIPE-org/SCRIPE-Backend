using AstraFlow.Mapper;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Queries.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Queries.Tenant;

using Tenant = Identity.Domain.Entities.Tenant;

public sealed class GetTenantChildrenScopeAuthorizationTests
{
    private static readonly Guid ParentTenantId = Guid.Parse(
        "11111111-1111-1111-1111-111111111111"
    );
    private static readonly Guid ChildTenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task Handle_UsesSubTenantPermissionScopeInsteadOfGeneralTenantViewScope()
    {
        var parent = new Tenant
        {
            Id = ParentTenantId,
            Name = "Parent",
            Code = "PARENT",
        };
        var child = new Tenant
        {
            Id = ChildTenantId,
            ParentTenantId = ParentTenantId,
            Name = "Child",
            Code = "CHILD",
        };
        var repository = Substitute.For<ITenantRepository>();
        repository.GetByIdAsync(ParentTenantId, Arg.Any<CancellationToken>()).Returns(parent);
        repository
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Tenant>>([parent, child]));
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("encrypted-parent").Returns(ParentTenantId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.view_subTenants").Returns(true);
        currentUser.CanAccessTenant(ParentTenantId).Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.view_subTenants", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([ParentTenantId, ChildTenantId]));
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([ParentTenantId]));
        var mapper = Substitute.For<IMapper>();
        mapper
            .Map<TenantTreeNode>(child)
            .Returns(new TenantTreeNode { Name = "Child", Code = "CHILD" });
        var subscriptionStatus = Substitute.For<ISubscriptionStatusProvider>();
        subscriptionStatus
            .GetBatchSubscriptionStatusAsync(
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(new Dictionary<Guid, string> { [ChildTenantId] = "Active" }));

        var handler = new GetTenantChildrenQueryHandler(
            repository,
            encryption,
            dataScope,
            currentUser,
            subscriptionStatus,
            mapper,
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new GetTenantChildrenQuery("encrypted-parent", null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value.Single().Name.Should().Be("Child");
        await dataScope
            .Received(1)
            .GetAccessibleTenantIdsAsync("tenants.view_subTenants", Arg.Any<CancellationToken>());
        await dataScope
            .DidNotReceive()
            .GetAccessibleTenantIdsAsync("tenants.view", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsTenantlessNonProtectedAdminEvenWithUnrestrictedPermissionScope()
    {
        var repository = Substitute.For<ITenantRepository>();
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("encrypted-parent").Returns(ParentTenantId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.view_subTenants").Returns(true);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.CanAccessTenant(ParentTenantId).Returns(false);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.view_subTenants", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));

        var handler = new GetTenantChildrenQueryHandler(
            repository,
            encryption,
            dataScope,
            currentUser,
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<IMapper>(),
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new GetTenantChildrenQuery("encrypted-parent", null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await repository.DidNotReceive().GetByIdAsync(ParentTenantId, Arg.Any<CancellationToken>());
        await dataScope
            .DidNotReceive()
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
