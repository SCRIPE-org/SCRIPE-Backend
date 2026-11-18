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

public sealed class ScopedTenantDetailQueryHandlerTests
{
    private static readonly Guid HomeTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ChildTenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task GetTenantById_UsesTenantDetailsPermissionScopeForAccessibleChild()
    {
        var tenant = new Tenant
        {
            Id = ChildTenantId,
            Name = "Child",
            Code = "CHILD",
        };
        var tenantResponse = new TenantResponse(
            "encrypted-child",
            "Child",
            "CHILD",
            null,
            null,
            1,
            null,
            null,
            true,
            false,
            null,
            null,
            DateTime.UtcNow,
            0,
            0,
            null,
            null
        );
        var tenants = Substitute.For<ITenantRepository>();
        tenants
            .GetByIdAsync(ChildTenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("encrypted-child").Returns(ChildTenantId);
        var mapper = Substitute.For<IMapper>();
        mapper.Map<TenantResponse>(tenant).Returns(tenantResponse);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.view_details").Returns(true);
        currentUser.CanAccessTenant(ChildTenantId).Returns(true);
        currentUser.TenantId.Returns(HomeTenantId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.view_details", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([HomeTenantId, ChildTenantId]));
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([HomeTenantId]));

        var handler = new GetTenantByIdQueryHandler(
            tenants,
            encryption,
            mapper,
            dataScope,
            currentUser,
            Substitute.For<ILocalizer>(),
            new NoOpSubscriptionPricingSummary()
        );

        var result = await handler.Handle(
            new GetTenantByIdQuery("encrypted-child"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(tenantResponse);
        await dataScope
            .Received(1)
            .GetAccessibleTenantIdsAsync("tenants.view_details", Arg.Any<CancellationToken>());
        await dataScope
            .DidNotReceive()
            .GetAccessibleTenantIdsAsync("tenants.view", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetTenantById_AllowsOwnTenantWithSelfPermissionAndOwnScope()
    {
        var tenant = new Tenant
        {
            Id = HomeTenantId,
            Name = "Home",
            Code = "HOME",
        };
        var tenantResponse = new TenantResponse(
            "encrypted-home",
            "Home",
            "HOME",
            null,
            null,
            0,
            null,
            null,
            true,
            false,
            null,
            null,
            DateTime.UtcNow,
            0,
            0,
            null,
            null
        );
        var tenants = Substitute.For<ITenantRepository>();
        tenants
            .GetByIdAsync(HomeTenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("encrypted-home").Returns(HomeTenantId);
        var mapper = Substitute.For<IMapper>();
        mapper.Map<TenantResponse>(tenant).Returns(tenantResponse);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.view_self").Returns(true);
        currentUser.TenantId.Returns(HomeTenantId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.view_self", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([HomeTenantId]));

        var handler = new GetTenantByIdQueryHandler(
            tenants,
            encryption,
            mapper,
            dataScope,
            currentUser,
            Substitute.For<ILocalizer>(),
            new NoOpSubscriptionPricingSummary()
        );

        var result = await handler.Handle(
            new GetTenantByIdQuery("encrypted-home"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await dataScope
            .Received(1)
            .GetAccessibleTenantIdsAsync("tenants.view_self", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetTenantStats_UsesTenantDetailsPermissionScopeForAccessibleChild()
    {
        var tenants = Substitute.For<ITenantRepository>();
        tenants
            .GetByIdAsync(ChildTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = ChildTenantId,
                    Name = "Child",
                    Code = "CHILD",
                }
            );
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("encrypted-child").Returns(ChildTenantId);
        var admins = Substitute.For<IAdminRepository>();
        var roles = Substitute.For<IRoleRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.view_details").Returns(true);
        currentUser.CanAccessTenant(ChildTenantId).Returns(true);
        currentUser.TenantId.Returns(HomeTenantId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.view_details", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([HomeTenantId, ChildTenantId]));
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([HomeTenantId]));

        var handler = new GetTenantStatsQueryHandler(
            tenants,
            admins,
            roles,
            encryption,
            dataScope,
            currentUser,
            Substitute.For<ILocalizer>(),
            new NoOpSubscriptionPricingSummary()
        );

        var result = await handler.Handle(
            new GetTenantStatsQuery("encrypted-child"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await dataScope
            .Received(1)
            .GetAccessibleTenantIdsAsync("tenants.view_details", Arg.Any<CancellationToken>());
        await dataScope
            .DidNotReceive()
            .GetAccessibleTenantIdsAsync("tenants.view", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetTenantStats_AllowsOwnTenantWithDashboardPermissionAndOwnScope()
    {
        var tenants = Substitute.For<ITenantRepository>();
        tenants
            .GetByIdAsync(HomeTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = HomeTenantId,
                    Name = "Home",
                    Code = "HOME",
                }
            );
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("encrypted-home").Returns(HomeTenantId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("dashboard.view").Returns(true);
        currentUser.TenantId.Returns(HomeTenantId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("dashboard.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([HomeTenantId]));

        var handler = new GetTenantStatsQueryHandler(
            tenants,
            Substitute.For<IAdminRepository>(),
            Substitute.For<IRoleRepository>(),
            encryption,
            dataScope,
            currentUser,
            Substitute.For<ILocalizer>(),
            new NoOpSubscriptionPricingSummary()
        );

        var result = await handler.Handle(
            new GetTenantStatsQuery("encrypted-home"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await dataScope
            .Received(1)
            .GetAccessibleTenantIdsAsync("dashboard.view", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetTenantById_DoesNotTreatUnrestrictedScopeAsPermission()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.view_details", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));

        var tenants = Substitute.For<ITenantRepository>();
        tenants
            .GetByIdAsync(ChildTenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = ChildTenantId,
                    Name = "Child",
                    Code = "CHILD",
                }
            );
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("encrypted-child").Returns(ChildTenantId);

        var handler = new GetTenantByIdQueryHandler(
            tenants,
            encryption,
            Substitute.For<IMapper>(),
            dataScope,
            currentUser,
            Substitute.For<ILocalizer>(),
            new NoOpSubscriptionPricingSummary()
        );

        var result = await handler.Handle(
            new GetTenantByIdQuery("encrypted-child"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await tenants
            .DidNotReceive()
            .GetByIdAsync(ChildTenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>());
    }
}
