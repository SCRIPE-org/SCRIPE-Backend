using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Tenant;
using Identity.Application.DTOs.Admin;
using Identity.Application.Queries.Tenant;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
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
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new GetTenantAdminsQuery("tenant", 1, 20, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await tenantRepository.DidNotReceive().GetByIdAsync(TenantId, Arg.Any<CancellationToken>());
        await adminRepository
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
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
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new GetTenantRolesQuery("tenant", 1, 20, null),
            CancellationToken.None
        );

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
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new GetTenantsQuery(1, 20, null, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await tenantRepository
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task UpdateTenantSettings_RejectsTenantlessCallerBeforeReadingTenant()
    {
        var tenantRepository = Substitute.For<ITenantRepository>();
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("tenant").Returns(TenantId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.update").Returns(true);
        currentUser.CanAccessTenant(TenantId).Returns(false);

        var handler = new UpdateTenantSettingsCommandHandler(
            tenantRepository,
            encryption,
            Substitute.For<IDataScopeService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<AstraFlow.Mediator.IPublisher>(),
            currentUser,
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new UpdateTenantSettingsCommand("tenant", CompanyName: "Changed"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await tenantRepository
            .DidNotReceive()
            .GetByIdWithSettingsAsync(TenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateTenant_RejectsTenantlessNonProtectedCallerCreatingRootTenant()
    {
        var tenantRepository = Substitute.For<ITenantRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.create").Returns(true);
        currentUser.CanAccessTenant((Guid?)null).Returns(false);

        var handler = new CreateTenantCommandHandler(
            tenantRepository,
            Substitute.For<IRoleRepository>(),
            Substitute.For<IAdminRepository>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<ITenantQuotaService>(),
            Substitute.For<IDataScopeService>(),
            Substitute.For<IFeatureChecker>(),
            Substitute.For<IEmailQueue>(),
            currentUser,
            Substitute.For<ILocalizer>(),
            Microsoft.Extensions.Options.Options.Create(new TenancySettings()),
            Substitute.For<ITenantUrlResolver>(),
            Substitute.For<IAuditService>(),
            Substitute.For<ILogger<CreateTenantCommandHandler>>()
        );

        var result = await handler.Handle(
            new CreateTenantCommand(
                "Root",
                "ROOT",
                null,
                null,
                null,
                "admin@example.test",
                null,
                "edition",
                null,
                null,
                null,
                null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await tenantRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Identity.Domain.Entities.Tenant>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateTenant_RejectsTenantlessCallerBeforeReadingTenant()
    {
        var tenantRepository = Substitute.For<ITenantRepository>();
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("tenant").Returns(TenantId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.update").Returns(true);
        currentUser.CanAccessTenant(TenantId).Returns(false);

        var handler = new UpdateTenantCommandHandler(
            tenantRepository,
            encryption,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IDataScopeService>(),
            Substitute.For<IAdminPermissionCache>(),
            currentUser,
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new UpdateTenantCommand("tenant", "Renamed", null, null, true),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await tenantRepository.DidNotReceive().GetByIdAsync(TenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteTenant_RejectsTenantlessCallerBeforeReadingTenant()
    {
        var tenantRepository = Substitute.For<ITenantRepository>();
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("tenant").Returns(TenantId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.delete").Returns(true);
        currentUser.CanAccessTenant(TenantId).Returns(false);

        var handler = new DeleteTenantCommandHandler(
            tenantRepository,
            Substitute.For<IAdminRepository>(),
            Substitute.For<IRoleRepository>(),
            Substitute.For<ICustomerAccountRepository>(),
            encryption,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IDataScopeService>(),
            Substitute.For<IAuditService>(),
            currentUser,
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IFeatureChecker>(),
            Substitute.For<ITenantQuotaService>(),
            Substitute.For<ITenantPermissionRepository>(),
            Substitute.For<ITenantDomainRepository>(),
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new DeleteTenantCommand("tenant"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await tenantRepository
            .DidNotReceive()
            .GetByIdAsync(TenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetCurrentTenantChildren_RejectsTenantlessNonProtectedCallerBeforeReadingTenants()
    {
        var tenantRepository = Substitute.For<ITenantRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.view").Returns(true);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.ClaimTenantId.Returns((Guid?)null);

        var handler = new GetCurrentTenantChildrenQueryHandler(
            tenantRepository,
            currentUser,
            Substitute.For<IDataScopeService>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<AstraFlow.Mapper.IMapper>(),
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new GetCurrentTenantChildrenQuery(1, 20, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await tenantRepository.DidNotReceive().GetAllAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetCurrentTenantHierarchy_RejectsTenantlessNonProtectedCallerBeforeReadingTenants()
    {
        var tenantRepository = Substitute.For<ITenantRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("admins.transfer").Returns(true);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.ClaimTenantId.Returns((Guid?)null);

        var handler = new GetCurrentTenantHierarchyQueryHandler(
            tenantRepository,
            currentUser,
            Substitute.For<IDataScopeService>(),
            Substitute.For<AstraFlow.Mapper.IMapper>(),
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new GetCurrentTenantHierarchyQuery(null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await tenantRepository.DidNotReceive().GetAllAsync(Arg.Any<CancellationToken>());
    }
}
