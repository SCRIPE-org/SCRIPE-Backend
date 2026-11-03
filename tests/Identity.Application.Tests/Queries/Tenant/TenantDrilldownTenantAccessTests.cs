using Core.Application.Abstractions;
using Core.Application.Localization;
using AwesomeAssertions;
using Identity.Application.DTOs.Admin;
using Identity.Application.Queries.Tenant;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Queries.Tenant;

public sealed class TenantDrilldownTenantAccessTests
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task GetTenantAdmins_RejectsTenantlessCallerEvenWhenPermissionScopeIsUnrestricted()
    {
        var adminRepository = Substitute.For<IAdminRepository>();
        var tenantRepository = Substitute.For<ITenantRepository>();
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("tenant").Returns(TenantId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.view_admins").Returns(true);
        currentUser.CanAccessTenant(TenantId).Returns(false);

        var handler = new GetTenantAdminsQueryHandler(
            adminRepository,
            tenantRepository,
            encryption,
            Substitute.For<IDataScopeService>(),
            currentUser,
            Substitute.For<AstraFlow.Mapper.IMapper>(),
            Substitute.For<ILocalizer>());

        var result = await handler.Handle(
            new GetTenantAdminsQuery("tenant", 1, 20, null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await tenantRepository.DidNotReceive().GetByIdAsync(TenantId, Arg.Any<CancellationToken>());
        await adminRepository.DidNotReceive().GetPagedAsync(
            Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<bool?>(),
            Arg.Any<IReadOnlyList<Guid>?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetTenantRoles_RejectsTenantlessCallerBeforeReadingTenant()
    {
        var tenantRepository = Substitute.For<ITenantRepository>();
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("tenant").Returns(TenantId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.view_roles").Returns(true);
        currentUser.CanAccessTenant(TenantId).Returns(false);

        var handler = new GetTenantRolesQueryHandler(
            Substitute.For<IRoleRepository>(),
            tenantRepository,
            encryption,
            Substitute.For<IDataScopeService>(),
            currentUser,
            Substitute.For<AstraFlow.Mapper.IMapper>(),
            Substitute.For<ILocalizer>());

        var result = await handler.Handle(
            new GetTenantRolesQuery("tenant", 1, 20, null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await tenantRepository.DidNotReceive().GetByIdAsync(TenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetTenants_RejectsTenantlessNonProtectedCallerWithTenantViewPermission()
    {
        var tenantRepository = Substitute.For<ITenantRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.view").Returns(true);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.ClaimTenantId.Returns((Guid?)null);

        var handler = new GetTenantsQueryHandler(
            tenantRepository,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IDataScopeService>(),
            currentUser,
            Substitute.For<AstraFlow.Mapper.IMapper>(),
            Substitute.For<ISubscriptionPricingSummary>(),
            Substitute.For<ILocalizer>());

        var result = await handler.Handle(
            new GetTenantsQuery(1, 20, null, null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await tenantRepository.DidNotReceive().GetPagedAsync(
            Arg.Any<int>(), Arg.Any<int>(), Arg.Any<Guid?>(), Arg.Any<string?>(),
            Arg.Any<IReadOnlyList<Guid>?>(), Arg.Any<CancellationToken>());
    }
}
