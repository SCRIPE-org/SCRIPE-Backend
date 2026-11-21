using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Events;
using Core.Domain.ReferenceData;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Tenant;
using Identity.Application.Commands.TenantDomain;
using Identity.Application.Events;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.BackgroundJobs;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Seeding;
using Identity.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Security and immutability tests covering:
/// 1. Tenant deletion, deactivation, creation rollback, permission mutation, and auto/primary domain removal blocks
/// 2. Subscription lifecycle event immunity (Suspend, Cancel, Expire, Change)
/// 3. Soft-delete cleanup purge exclusion for internal tenant and all child entities
/// 4. Multi-provider guardian trigger SQL generation (SqlServer, PostgreSQL, Oracle) and live SQLite trigger enforcement
/// </summary>
public sealed class InternalTenantImmutabilityAndGuardianTests
{
    private readonly IIdEncryptionService _enc = new IdEncryptionService(
        Microsoft.Extensions.Options.Options.Create(new IdEncryptionOptions())
    );

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());
        l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()}.notFound");
        return l;
    }

    private static ICurrentUser PlatformRootUser()
    {
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.TenantId.Returns((Guid?)null);
        user.EffectiveTenantId.Returns((Guid?)null);
        user.IsSystemProtectedAdmin.Returns(true);
        user.IsAuthenticated.Returns(true);
        user.HasPermission(Arg.Any<string>()).Returns(true);
        user.CanAccessTenant(Arg.Any<Guid>()).Returns(true);
        user.Permissions.Returns(
            new[] { "tenants.delete", "tenants.update", "tenants.cascade_delete" }
        );
        return user;
    }

    private static Tenant BuildInternalTenant() =>
        new()
        {
            Id = InternalTenantConstants.ScripeTenantId,
            Name = InternalTenantConstants.ScripeTenantName,
            Code = InternalTenantConstants.ScripeTenantCode,
            Kind = TenantKind.Internal,
            CountryCode = InternalTenantConstants.ScripeCountryCode,
            TimeZone = InternalTenantConstants.ScripeTimeZone,
            IsActive = true,
            IsSuspended = false,
            EditionName = InternalTenantConstants.ScripeInternalEditionName,
        };

    // ── 1. Identity Immutability Guards ────────────────────────────────────────

    /// <summary>
    /// Verifies that deleting an internal tenant is forbidden and performs no repository mutation.
    /// </summary>
    [Fact]
    public async Task DeleteTenant_ForInternalTenant_ReturnsForbidden_AndDoesNotDelete()
    {
        var internalTenant = BuildInternalTenant();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(internalTenant.Id, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(internalTenant);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        var handler = new DeleteTenantCommandHandler(
            tenantRepo,
            Substitute.For<IAdminRepository>(),
            Substitute.For<IRoleRepository>(),
            Substitute.For<IUserRepository>(),
            _enc,
            unitOfWork,
            dataScope,
            Substitute.For<IAuditService>(),
            PlatformRootUser(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IFeatureChecker>(),
            Substitute.For<ITenantQuotaService>(),
            Substitute.For<ITenantPermissionRepository>(),
            Substitute.For<ITenantDomainRepository>(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new DeleteTenantCommand(_enc.Encrypt(internalTenant.Id)),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        tenantRepo.DidNotReceiveWithAnyArgs().Delete(default!);
        await unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    /// <summary>
    /// Verifies that updating an internal tenant with <c>IsActive = false</c> is forbidden and leaves the workspace active.
    /// </summary>
    [Fact]
    public async Task UpdateTenant_DeactivatingInternalTenant_ReturnsForbidden_AndKeepsActive()
    {
        var internalTenant = BuildInternalTenant();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(internalTenant.Id, Arg.Any<CancellationToken>())
            .Returns(internalTenant);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        var handler = new UpdateTenantCommandHandler(
            tenantRepo,
            _enc,
            unitOfWork,
            dataScope,
            Substitute.For<IAdminPermissionCache>(),
            PlatformRootUser(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new UpdateTenantCommand(
                _enc.Encrypt(internalTenant.Id),
                "SCRIPE",
                "desc",
                "addr",
                IsActive: false
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        internalTenant.IsActive.Should().BeTrue();
        await unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    /// <summary>
    /// Verifies that changing <c>CountryCode</c> or <c>TimeZone</c> on an internal tenant returns
    /// <see cref="ErrorType.Forbidden"/> and preserves existing locale settings without saving.
    /// </summary>
    /// <param name="countryCode">The candidate <c>CountryCode</c> update payload.</param>
    /// <param name="timeZone">The candidate <c>TimeZone</c> update payload.</param>
    /// <param name="useScripeIdWithCustomerKind">
    /// When <c>true</c>, verifies protection by <see cref="InternalTenantConstants.ScripeTenantId"/> even if
    /// <see cref="Tenant.Kind"/> were not <see cref="TenantKind.Internal"/>.
    /// </param>
    [Theory]
    [InlineData("SA", null, false)]
    [InlineData("us", null, false)]
    [InlineData("", null, false)]
    [InlineData(null, "Asia/Riyadh", false)]
    [InlineData(null, "UTC", false)]
    [InlineData(null, "", false)]
    [InlineData("AE", "Asia/Dubai", true)]
    public async Task UpdateTenant_ChangingCountryCodeOrTimeZoneOnInternalTenant_ReturnsForbidden(
        string? countryCode,
        string? timeZone,
        bool useScripeIdWithCustomerKind
    )
    {
        var internalTenant = BuildInternalTenant();
        if (useScripeIdWithCustomerKind)
        {
            internalTenant.Kind = TenantKind.Customer;
        }
        else
        {
            internalTenant.Id = Guid.NewGuid();
        }

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(internalTenant.Id, Arg.Any<CancellationToken>())
            .Returns(internalTenant);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        var handler = new UpdateTenantCommandHandler(
            tenantRepo,
            _enc,
            unitOfWork,
            dataScope,
            Substitute.For<IAdminPermissionCache>(),
            PlatformRootUser(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new UpdateTenantCommand(
                _enc.Encrypt(internalTenant.Id),
                "SCRIPE",
                "desc",
                "addr",
                IsActive: true,
                CountryCode: countryCode,
                TimeZone: timeZone
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Message.Should().Be("tenant.internalLocaleImmutable");
        internalTenant.CountryCode.Should().Be(InternalTenantConstants.ScripeCountryCode);
        internalTenant.TimeZone.Should().Be(InternalTenantConstants.ScripeTimeZone);
        await unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    /// <summary>
    /// Verifies that updating profile metadata on an internal tenant with <c>IsActive = true</c> succeeds
    /// when <c>CountryCode</c> and <c>TimeZone</c> are omitted or match the existing normalized values.
    /// </summary>
    /// <param name="countryCode">The omitted or matching <c>CountryCode</c> value.</param>
    /// <param name="timeZone">The omitted or matching <c>TimeZone</c> value.</param>
    [Theory]
    [InlineData(null, null)]
    [InlineData("EG", "Africa/Cairo")]
    [InlineData(" eg ", " Africa/Cairo ")]
    public async Task UpdateTenant_MatchingOrNullLocaleOnInternalTenant_AllowsProfileUpdate(
        string? countryCode,
        string? timeZone
    )
    {
        var internalTenant = BuildInternalTenant();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(internalTenant.Id, Arg.Any<CancellationToken>())
            .Returns(internalTenant);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        var handler = new UpdateTenantCommandHandler(
            tenantRepo,
            _enc,
            unitOfWork,
            dataScope,
            Substitute.For<IAdminPermissionCache>(),
            PlatformRootUser(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new UpdateTenantCommand(
                _enc.Encrypt(internalTenant.Id),
                "SCRIPE HQ",
                "Updated description",
                "Cairo HQ",
                IsActive: true,
                CountryCode: countryCode,
                TimeZone: timeZone
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        internalTenant.Name.Should().Be("SCRIPE HQ");
        internalTenant.Description.Should().Be("Updated description");
        internalTenant.Address.Should().Be("Cairo HQ");
        internalTenant.CountryCode.Should().Be(InternalTenantConstants.ScripeCountryCode);
        internalTenant.TimeZone.Should().Be(InternalTenantConstants.ScripeTimeZone);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies that commercial tenants can still update <c>CountryCode</c> and <c>TimeZone</c> normally.
    /// </summary>
    [Fact]
    public async Task UpdateTenant_ChangingLocaleOnCommercialTenant_Succeeds()
    {
        var commercialTenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = "Al Ahly",
            Code = "AHLY",
            Kind = TenantKind.Customer,
            CountryCode = "EG",
            TimeZone = "Africa/Cairo",
            IsActive = true,
        };
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(commercialTenant.Id, Arg.Any<CancellationToken>())
            .Returns(commercialTenant);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        var handler = new UpdateTenantCommandHandler(
            tenantRepo,
            _enc,
            unitOfWork,
            dataScope,
            Substitute.For<IAdminPermissionCache>(),
            PlatformRootUser(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new UpdateTenantCommand(
                _enc.Encrypt(commercialTenant.Id),
                "Al Ahly Global",
                null,
                null,
                IsActive: true,
                CountryCode: " ae ",
                TimeZone: " Asia/Dubai "
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        commercialTenant.CountryCode.Should().Be("AE");
        commercialTenant.TimeZone.Should().Be("Asia/Dubai");
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies that rolling back tenant creation for an internal tenant is forbidden and leaves the workspace intact.
    /// </summary>
    [Fact]
    public async Task RollbackTenantCreation_ForInternalTenant_ReturnsForbidden_AndDoesNotDelete()
    {
        var internalTenant = BuildInternalTenant();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(internalTenant.Id, Arg.Any<CancellationToken>())
            .Returns(internalTenant);
        var adminRepo = Substitute.For<IAdminRepository>();
        var roleRepo = Substitute.For<IRoleRepository>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        var handler = new RollbackTenantCreationCommandHandler(
            tenantRepo,
            adminRepo,
            roleRepo,
            _enc,
            unitOfWork,
            Substitute.For<IAuditService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<ITenantQuotaService>(),
            Substitute.For<ITenantPermissionRepository>(),
            Substitute.For<ITenantDomainRepository>()
        );

        var result = await handler.Handle(
            new RollbackTenantCreationCommand(_enc.Encrypt(internalTenant.Id)),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        tenantRepo.DidNotReceiveWithAnyArgs().Delete(default!);
        await adminRepo
            .DidNotReceiveWithAnyArgs()
            .BulkSoftDeleteByTenantIdsAsync(default!, default, default);
        await roleRepo
            .DidNotReceiveWithAnyArgs()
            .BulkSoftDeleteByTenantIdsAsync(default!, default, default);
        await unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    /// <summary>
    /// Verifies that directly overwriting the permission pool of an internal tenant returns forbidden without persistence writes.
    /// </summary>
    [Fact]
    public async Task UpdateTenantPermissions_ForInternalTenant_ReturnsForbidden_AndDoesNotMutate()
    {
        var internalTenant = BuildInternalTenant();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(internalTenant.Id, Arg.Any<CancellationToken>())
            .Returns(internalTenant);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        var permRepo = Substitute.For<IPermissionRepository>();
        permRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Permission>());

        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        var rolePermRepo = Substitute.For<IRolePermissionRepository>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        var handler = new UpdateTenantPermissionsCommandHandler(
            tenantRepo,
            permRepo,
            tenantPermRepo,
            rolePermRepo,
            _enc,
            unitOfWork,
            dataScope,
            PlatformRootUser(),
            Substitute.For<IAuditService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IPublisher>(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new UpdateTenantPermissionsCommand(_enc.Encrypt(internalTenant.Id), []),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await tenantPermRepo.DidNotReceiveWithAnyArgs().DeleteAsync(default, default, default);
        await tenantPermRepo
            .DidNotReceiveWithAnyArgs()
            .HardDeletePermissionsFromTenantsAsync(default!, default!, default);
        await unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    /// <summary>
    /// Verifies that removing an <c>auto</c> or primary domain from an internal tenant returns forbidden.
    /// </summary>
    /// <param name="domainType">The domain classification under test (<c>auto</c> or <c>custom</c>).</param>
    /// <param name="isPrimary">Whether the domain record is flagged as the primary tenant domain.</param>
    [Theory]
    [InlineData("auto", true)]
    [InlineData("custom", true)]
    public async Task RemoveTenantDomain_AutoOrPrimaryDomainOnInternalTenant_ReturnsForbidden(
        string domainType,
        bool isPrimary
    )
    {
        var internalTenant = BuildInternalTenant();
        var domain = new TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = internalTenant.Id,
            Domain = InternalTenantConstants.ScripePrimarySubdomain,
            Type = domainType,
            IsPrimary = isPrimary,
            IsVerified = true,
        };

        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo.GetByIdAsync(domain.Id, Arg.Any<CancellationToken>()).Returns(domain);
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        var handler = new RemoveTenantDomainCommandHandler(
            domainRepo,
            unitOfWork,
            _enc,
            CreateLocalizer(),
            PlatformRootUser()
        );

        var result = await handler.Handle(
            new RemoveTenantDomainCommand(_enc.Encrypt(internalTenant.Id), _enc.Encrypt(domain.Id)),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        domainRepo.DidNotReceiveWithAnyArgs().Delete(default!);
        await unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    // ── 2. Subscription Lifecycle Event Immunity ───────────────────────────────

    /// <summary>
    /// Verifies that subscription suspension events targeting an internal tenant are ignored without suspension.
    /// </summary>
    [Fact]
    public async Task SubscriptionSuspendedEvent_ForInternalTenant_IsIgnored()
    {
        var internalTenant = BuildInternalTenant();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(internalTenant.Id, Arg.Any<CancellationToken>())
            .Returns(internalTenant);

        var adminRepo = Substitute.For<IAdminRepository>();
        var uow = Substitute.For<IUnitOfWork>();

        var handler = new SubscriptionSuspendedEventHandler(
            adminRepo,
            tenantRepo,
            uow,
            NullLogger<SubscriptionSuspendedEventHandler>.Instance
        );

        await handler.Handle(
            new DomainEventNotification<SubscriptionSuspendedEvent>(
                new SubscriptionSuspendedEvent(internalTenant.Id, "Payment failed")
            ),
            CancellationToken.None
        );

        internalTenant.IsSuspended.Should().BeFalse();
        await adminRepo
            .DidNotReceiveWithAnyArgs()
            .BulkUpdateStatusAsync(default!, default, default, default, default);
        tenantRepo.DidNotReceiveWithAnyArgs().Update(default!);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    /// <summary>
    /// Verifies that subscription cancellation events targeting an internal tenant are ignored without suspension.
    /// </summary>
    [Fact]
    public async Task SubscriptionCanceledEvent_ForInternalTenant_IsIgnored()
    {
        var internalTenant = BuildInternalTenant();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(internalTenant.Id, Arg.Any<CancellationToken>())
            .Returns(internalTenant);

        var adminRepo = Substitute.For<IAdminRepository>();
        var uow = Substitute.For<IUnitOfWork>();

        var handler = new SubscriptionCanceledEventHandler(
            adminRepo,
            tenantRepo,
            uow,
            NullLogger<SubscriptionCanceledEventHandler>.Instance
        );

        await handler.Handle(
            new DomainEventNotification<SubscriptionCanceledEvent>(
                new SubscriptionCanceledEvent(internalTenant.Id, "Canceled")
            ),
            CancellationToken.None
        );

        internalTenant.IsSuspended.Should().BeFalse();
        internalTenant.EditionName.Should().Be(InternalTenantConstants.ScripeInternalEditionName);
        await adminRepo
            .DidNotReceiveWithAnyArgs()
            .BulkUpdateStatusAsync(default!, default, default, default, default);
        tenantRepo.DidNotReceiveWithAnyArgs().Update(default!);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    /// <summary>
    /// Verifies that subscription expiration events targeting an internal tenant are ignored without suspension.
    /// </summary>
    [Fact]
    public async Task SubscriptionExpiredEvent_ForInternalTenant_IsIgnored()
    {
        var internalTenant = BuildInternalTenant();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(internalTenant.Id, Arg.Any<CancellationToken>())
            .Returns(internalTenant);

        var adminRepo = Substitute.For<IAdminRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();

        var handler = new SubscriptionExpiredEventHandler(
            adminRepo,
            tenantRepo,
            uow,
            NullLogger<SubscriptionExpiredEventHandler>.Instance
        );

        await handler.Handle(
            new DomainEventNotification<SubscriptionExpiredEvent>(
                new SubscriptionExpiredEvent(
                    internalTenant.Id,
                    Guid.NewGuid(),
                    InternalTenantConstants.ScripeInternalEditionName,
                    DateTime.UtcNow,
                    "Expired"
                )
            ),
            CancellationToken.None
        );

        internalTenant.IsSuspended.Should().BeFalse();
        internalTenant.EditionName.Should().Be(InternalTenantConstants.ScripeInternalEditionName);
        await adminRepo
            .DidNotReceiveWithAnyArgs()
            .BulkUpdateStatusAsync(default!, default, default, default, default);
        tenantRepo.DidNotReceiveWithAnyArgs().Update(default!);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    /// <summary>
    /// Verifies that subscription change events carrying revocations or commercial overwrites for an internal tenant are ignored.
    /// </summary>
    [Fact]
    public async Task SubscriptionChangedEvent_RevocationOrCommercialOverwriteForInternalTenant_IsIgnored()
    {
        var internalTenant = BuildInternalTenant();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(internalTenant.Id, Arg.Any<CancellationToken>())
            .Returns(internalTenant);

        var permManager = Substitute.For<ITenantPermissionManager>();
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        var roleRepo = Substitute.For<IRoleRepository>();
        var uow = Substitute.For<IUnitOfWork>();

        var handler = new SubscriptionChangedEventHandler(
            permManager,
            tenantPermRepo,
            tenantRepo,
            roleRepo,
            uow,
            Substitute.For<IAdminPermissionCache>(),
            NullLogger<SubscriptionChangedEventHandler>.Instance
        );

        await handler.Handle(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: internalTenant.Id,
                    EditionId: Guid.NewGuid(),
                    EditionName: "sports-starter",
                    EndDate: DateTime.UtcNow,
                    EffectiveFeatures: new Dictionary<string, string>(),
                    SubscriptionStatus: "Canceled",
                    AssignedByAdminId: Guid.NewGuid()
                )
            ),
            CancellationToken.None
        );

        internalTenant.EditionName.Should().Be(InternalTenantConstants.ScripeInternalEditionName);
        internalTenant.IsSuspended.Should().BeFalse();
        await permManager
            .DidNotReceiveWithAnyArgs()
            .SyncPermissionsForModulesAsync(default, default!, default!, default, default);
        tenantRepo.DidNotReceiveWithAnyArgs().Update(default!);
    }

    // ── 3. Soft-Delete Cleanup Job Exclusions (Real SQLite Relational DB) ──────

    /// <summary>
    /// Verifies that the Identity soft-delete cleanup job preserves internal tenants and all child records while purging expired customer data.
    /// </summary>
    [Fact]
    public async Task IdentitySoftDeleteCleanupJob_PreservesInternalTenantAndAllChildren_WhilePurgingExpiredCustomerRecords()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await using var db = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer" }
        );
        await db.Database.EnsureCreatedAsync();

        var staleDeletedAt = DateTime.UtcNow.AddDays(-60);
        var customerTenantId = Guid.NewGuid();
        var permId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var menuItemId = Guid.NewGuid();

        db.Permissions.Add(
            new Permission
            {
                Id = permId,
                Resource = "tenants",
                Action = "view",
            }
        );
        db.Workspaces.Add(
            new Workspace
            {
                Id = workspaceId,
                Key = "platform",
                NameEn = "Platform",
                NameAr = "المنصة",
            }
        );
        db.MenuItems.Add(
            new MenuItem
            {
                Id = menuItemId,
                WorkspaceId = workspaceId,
                Slug = "tenants",
                NameEn = "Tenants",
                NameAr = "المستأجرون",
            }
        );

        var scripeTenant = BuildInternalTenant();
        scripeTenant.IsDeleted = true;
        scripeTenant.DeletedAt = staleDeletedAt;

        var customerTenant = new Tenant
        {
            Id = customerTenantId,
            Name = "Expired Club",
            Code = "EXPIRED",
            Kind = TenantKind.Customer,
            IsDeleted = true,
            DeletedAt = staleDeletedAt,
        };
        db.Tenants.AddRange(scripeTenant, customerTenant);

        var scripeAdminId = InternalTenantConstants.ScripeTenantAdminId;
        var customerAdminId = Guid.NewGuid();
        db.Admins.AddRange(
            new Admin
            {
                Id = scripeAdminId,
                TenantId = scripeTenant.Id,
                Email = "seif@scripe.org",
                Username = "scripeadmin",
                PasswordHash = "hash",
                IsProtected = true,
                IsLastSuperAdminInTenant = true,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new Admin
            {
                Id = customerAdminId,
                TenantId = customerTenantId,
                Email = "cust@expired.com",
                Username = "custadmin",
                PasswordHash = "hash",
                IsProtected = false,
                IsLastSuperAdminInTenant = false,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        var scripeRoleId = Guid.NewGuid();
        var customerRoleId = Guid.NewGuid();
        db.Roles.AddRange(
            new Role
            {
                Id = scripeRoleId,
                TenantId = scripeTenant.Id,
                NameEn = "SCRIPE SA",
                NameAr = "SCRIPE SA",
                Code = "T_SCRIPE_SA",
                IsDeletable = false,
                IsTenantSuperAdmin = true,
                IsPermissionLocked = true,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new Role
            {
                Id = customerRoleId,
                TenantId = customerTenantId,
                NameEn = "Cust Role",
                NameAr = "Cust Role",
                Code = "CUST_ROLE",
                IsDeletable = true,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        db.AdminRoles.AddRange(
            new AdminRole
            {
                Id = Guid.NewGuid(),
                AdminId = scripeAdminId,
                RoleId = scripeRoleId,
                TenantId = scripeTenant.Id,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new AdminRole
            {
                Id = Guid.NewGuid(),
                AdminId = customerAdminId,
                RoleId = customerRoleId,
                TenantId = customerTenantId,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        db.TenantPermissions.AddRange(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = scripeTenant.Id,
                PermissionId = permId,
                AssignedBy = scripeAdminId,
                AssignedAt = staleDeletedAt,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = customerTenantId,
                PermissionId = permId,
                AssignedBy = customerAdminId,
                AssignedAt = staleDeletedAt,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        db.RolePermissions.AddRange(
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = scripeRoleId,
                PermissionId = permId,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = customerRoleId,
                PermissionId = permId,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        db.RoleMenuItems.AddRange(
            new RoleMenuItem
            {
                Id = Guid.NewGuid(),
                RoleId = scripeRoleId,
                MenuItemId = menuItemId,
                IsVisible = true,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new RoleMenuItem
            {
                Id = Guid.NewGuid(),
                RoleId = customerRoleId,
                MenuItemId = menuItemId,
                IsVisible = true,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        db.TenantSettings.AddRange(
            new TenantSettings
            {
                Id = Guid.NewGuid(),
                TenantId = scripeTenant.Id,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new TenantSettings
            {
                Id = Guid.NewGuid(),
                TenantId = customerTenantId,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        var scripeUserId = Guid.NewGuid();
        var customerUserId = Guid.NewGuid();
        db.Users.AddRange(
            new User
            {
                Id = scripeUserId,
                TenantId = scripeTenant.Id,
                Username = "scripeuser",
                PasswordHash = "hash",
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new User
            {
                Id = customerUserId,
                TenantId = customerTenantId,
                Username = "custuser",
                PasswordHash = "hash",
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        db.RefreshTokens.AddRange(
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                AdminId = scripeAdminId,
                Token = "tok-scripe",
                ExpiresAt = DateTime.UtcNow.AddDays(1),
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                AdminId = customerAdminId,
                Token = "tok-cust",
                ExpiresAt = DateTime.UtcNow.AddDays(1),
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        db.OtpCodes.AddRange(
            new OtpCode
            {
                Id = Guid.NewGuid(),
                AdminId = scripeAdminId,
                Code = "111111",
                Email = "seif@scripe.org",
                ExpiresAt = DateTime.UtcNow.AddMinutes(5),
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new OtpCode
            {
                Id = Guid.NewGuid(),
                AdminId = customerAdminId,
                Code = "222222",
                Email = "cust@expired.com",
                ExpiresAt = DateTime.UtcNow.AddMinutes(5),
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        db.TenantMenuOverrides.AddRange(
            new TenantMenuOverride
            {
                Id = Guid.NewGuid(),
                TenantId = scripeTenant.Id,
                MenuItemId = menuItemId,
                Scope = MenuOverrideScope.Tenant,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new TenantMenuOverride
            {
                Id = Guid.NewGuid(),
                TenantId = customerTenantId,
                MenuItemId = menuItemId,
                Scope = MenuOverrideScope.Tenant,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        await db.SaveChangesAsync();

        var job = new IdentitySoftDeleteCleanupJob(
            db,
            Microsoft.Extensions.Options.Options.Create(
                new SoftDeleteCleanupOptions { RetentionDays = 30, BatchSize = 500 }
            ),
            NullLogger<IdentitySoftDeleteCleanupJob>.Instance
        );

        await job.ExecuteAsync(CancellationToken.None);

        db.ChangeTracker.Clear();

        // Internal tenant & ALL its children MUST remain intact (and guardian flags NOT unlocked!)
        (await db.Tenants.IgnoreQueryFilters().AnyAsync(t => t.Id == scripeTenant.Id))
            .Should()
            .BeTrue();
        var persistedAdmin = await db
            .Admins.IgnoreQueryFilters()
            .SingleAsync(a => a.Id == scripeAdminId);
        persistedAdmin.IsProtected.Should().BeTrue();
        persistedAdmin.IsLastSuperAdminInTenant.Should().BeTrue();

        var persistedRole = await db
            .Roles.IgnoreQueryFilters()
            .SingleAsync(r => r.Id == scripeRoleId);
        persistedRole.IsDeletable.Should().BeFalse();
        persistedRole.IsTenantSuperAdmin.Should().BeTrue();
        persistedRole.IsPermissionLocked.Should().BeTrue();

        (await db.AdminRoles.IgnoreQueryFilters().CountAsync(ar => ar.TenantId == scripeTenant.Id))
            .Should()
            .Be(1);
        (
            await db
                .TenantPermissions.IgnoreQueryFilters()
                .CountAsync(tp => tp.TenantId == scripeTenant.Id)
        )
            .Should()
            .Be(1);
        (await db.RolePermissions.IgnoreQueryFilters().CountAsync(rp => rp.RoleId == scripeRoleId))
            .Should()
            .Be(1);
        (await db.RoleMenuItems.IgnoreQueryFilters().CountAsync(rm => rm.RoleId == scripeRoleId))
            .Should()
            .Be(1);
        (
            await db
                .TenantSettings.IgnoreQueryFilters()
                .CountAsync(ts => ts.TenantId == scripeTenant.Id)
        )
            .Should()
            .Be(1);
        (await db.Users.IgnoreQueryFilters().CountAsync(u => u.TenantId == scripeTenant.Id))
            .Should()
            .Be(1);
        (await db.RefreshTokens.IgnoreQueryFilters().CountAsync(rt => rt.AdminId == scripeAdminId))
            .Should()
            .Be(1);
        (await db.OtpCodes.IgnoreQueryFilters().CountAsync(o => o.AdminId == scripeAdminId))
            .Should()
            .Be(1);
        (
            await db
                .TenantMenuOverrides.IgnoreQueryFilters()
                .CountAsync(o => o.TenantId == scripeTenant.Id)
        )
            .Should()
            .Be(1);

        // Customer expired soft-deleted tenant & children MUST be hard-deleted
        (await db.Tenants.IgnoreQueryFilters().AnyAsync(t => t.Id == customerTenantId))
            .Should()
            .BeFalse();
        (await db.Admins.IgnoreQueryFilters().AnyAsync(a => a.Id == customerAdminId))
            .Should()
            .BeFalse();
        (await db.Roles.IgnoreQueryFilters().AnyAsync(r => r.Id == customerRoleId))
            .Should()
            .BeFalse();
        (
            await db
                .TenantPermissions.IgnoreQueryFilters()
                .AnyAsync(tp => tp.TenantId == customerTenantId)
        )
            .Should()
            .BeFalse();
        (
            await db
                .TenantSettings.IgnoreQueryFilters()
                .AnyAsync(ts => ts.TenantId == customerTenantId)
        )
            .Should()
            .BeFalse();
        (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Id == customerUserId))
            .Should()
            .BeFalse();
        (await db.RefreshTokens.IgnoreQueryFilters().AnyAsync(rt => rt.AdminId == customerAdminId))
            .Should()
            .BeFalse();
        (await db.OtpCodes.IgnoreQueryFilters().AnyAsync(o => o.AdminId == customerAdminId))
            .Should()
            .BeFalse();
    }

    // ── 4. Guardian Triggers (Live SQLite Execution) ───────────────────────────

    /// <summary>
    /// Verifies that seeded SQLite guardian triggers block DELETE, soft-delete, deactivation, suspension, and immutable column changes on internal tenants.
    /// </summary>
    [Fact]
    public async Task GuardianTriggerSeeder_SqliteTriggers_BlockDeleteSoftDeleteDeactivateSuspendAndImmutableFields_OnInternalTenant()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await using var db = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer" }
        );
        await db.Database.EnsureCreatedAsync();

        var tenant = BuildInternalTenant();
        var customerTenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = "Customer",
            Code = "CUST1",
            Kind = TenantKind.Customer,
            IsActive = true,
        };
        db.Tenants.AddRange(tenant, customerTenant);
        await db.SaveChangesAsync();

        // Install triggers (run twice to verify idempotency)
        await GuardianTriggerSeeder.EnsureAsync(db, NullLogger.Instance, CancellationToken.None);
        await GuardianTriggerSeeder.EnsureAsync(db, NullLogger.Instance, CancellationToken.None);

        var tenantIdUpper = tenant.Id.ToString().ToUpperInvariant();
        var customerIdUpper = customerTenant.Id.ToString().ToUpperInvariant();

        // All destructive SQL mutations against internal tenant MUST throw GUARDIAN_ERROR
        var blockedSqlStatements = new[]
        {
            $"DELETE FROM Tenants WHERE UPPER(Id) = '{tenantIdUpper}'",
            $"UPDATE Tenants SET IsDeleted = 1 WHERE UPPER(Id) = '{tenantIdUpper}'",
            $"UPDATE Tenants SET IsActive = 0 WHERE UPPER(Id) = '{tenantIdUpper}'",
            $"UPDATE Tenants SET IsSuspended = 1 WHERE UPPER(Id) = '{tenantIdUpper}'",
            $"UPDATE Tenants SET Kind = 'Customer' WHERE UPPER(Id) = '{tenantIdUpper}'",
            $"UPDATE Tenants SET Code = 'HIJACK' WHERE UPPER(Id) = '{tenantIdUpper}'",
            $"UPDATE Tenants SET ParentTenantId = '{customerIdUpper}' WHERE UPPER(Id) = '{tenantIdUpper}'",
        };

#pragma warning disable EF1002
        foreach (var sql in blockedSqlStatements)
        {
            Func<Task> act = () => db.Database.ExecuteSqlRawAsync(sql);
            var ex = await act.Should().ThrowAsync<SqliteException>();
            ex.Which.Message.Should().Contain("GUARDIAN_ERROR:");
        }

        // Safe non-immutable update on internal tenant succeeds
        await db.Database.ExecuteSqlRawAsync(
            $"UPDATE Tenants SET Name = 'SCRIPE HQ' WHERE UPPER(Id) = '{tenantIdUpper}'"
        );

        // Customer tenant remains mutable and deletable
        await db.Database.ExecuteSqlRawAsync(
            $"DELETE FROM Tenants WHERE UPPER(Id) = '{customerIdUpper}'"
        );
#pragma warning restore EF1002
    }

    /// <summary>
    /// Verifies that SQL Server, PostgreSQL, and Oracle guardian trigger DDL scripts use exact migration identifiers and valid Oracle casing.
    /// </summary>
    [Fact]
    public void GuardianTriggerSeeder_ThreeDbStatements_UseExactSnapshotIdentifiers_AndFixOracleBugs()
    {
        var sqlServer = string.Join(
            "\n",
            GuardianTriggerSeeder.GetSqlServerTriggerStatements("identity")
        );
        sqlServer.Should().Contain("[identity].TR_GUARDIAN_TENANT_DELETE");
        sqlServer.Should().Contain("[identity].TR_GUARDIAN_TENANT_UPDATE");
        sqlServer.Should().Contain("ON [identity].Tenants");
        sqlServer.Should().Contain("Kind = N'Internal'");

        var postgres = string.Join(
            "\n",
            GuardianTriggerSeeder.GetPostgreSqlTriggerStatements("identity")
        );
        postgres.Should().Contain("tr_guardian_tenant_delete ON \"identity\".tenants");
        postgres.Should().Contain("tr_guardian_tenant_update ON \"identity\".tenants");
        postgres.Should().Contain("OLD.kind = 'Internal'");
        postgres.Should().Contain("NEW.is_deleted");
        postgres.Should().Contain("NEW.is_active");
        postgres.Should().Contain("NEW.is_suspended");
        postgres.Should().Contain("NEW.parent_tenant_id");

        var oracle = string.Join(
            "\n",
            GuardianTriggerSeeder.GetOracleTriggerStatements("IDENTITY")
        );
        oracle.Should().Contain("\"IDENTITY\".\"TR_GUARDIAN_ADMIN_DELETE\"");
        oracle.Should().Contain("\"IDENTITY\".\"ADMINS\"");
        oracle.Should().Contain("\"IS_PROTECTED\"");
        oracle.Should().Contain("\"IS_LAST_SUPER_ADMIN_IN_TENANT\"");
        oracle.Should().Contain("\"IDENTITY\".\"ROLES\"");
        oracle.Should().Contain("\"IS_DELETABLE\"");
        oracle.Should().Contain("\"IS_TENANT_SUPER_ADMIN\"");
        oracle.Should().Contain("\"IS_DEFAULT_ROLE\"");
        oracle.Should().Contain("\"IS_PERMISSION_LOCKED\"");
        oracle.Should().Contain("\"IDENTITY\".\"ROLE_PERMISSIONS\"");
        oracle.Should().Contain("\"ROLE_ID\"");
        oracle.Should().Contain("\"IDENTITY\".\"TR_GUARDIAN_TENANT_DELETE\"");
        oracle.Should().Contain("\"IDENTITY\".\"TR_GUARDIAN_TENANT_UPDATE\"");
        oracle.Should().Contain("ON \"IDENTITY\".\"TENANTS\"");
        oracle.Should().Contain(":OLD.\"KIND\" = N'Internal'");
        oracle.Should().Contain(":NEW.\"IS_DELETED\"");
        oracle.Should().Contain(":NEW.\"IS_ACTIVE\"");
        oracle.Should().Contain(":NEW.\"IS_SUSPENDED\"");
        oracle.Should().Contain(":NEW.\"CODE\"");
        oracle.Should().Contain(":NEW.\"PARENT_TENANT_ID\"");

        // Pre-existing broken Oracle identifiers must never reappear
        oracle.Should().NotContain("ON ADMINS");
        oracle.Should().NotContain("ISPROTECTED");
        oracle.Should().NotContain("ISLASTSUPERADMININTENANT");
        oracle.Should().NotContain("ON ROLES");
        oracle.Should().NotContain("ISDELETABLE");
        oracle.Should().NotContain("ISTENANTSUPERADMIN");
        oracle.Should().NotContain("ISDEFAULTROLE");
        oracle.Should().NotContain("ON ROLEPERMISSIONS");
        oracle.Should().NotContain("ISPERMISSIONLOCKED");
        oracle.Should().NotContain("ROLEID");
    }

    /// <summary>
    /// Verifies that <see cref="TenantGuardianService"/> enforces internal tenant immutability validations and records corresponding security audit events.
    /// </summary>
    [Fact]
    public async Task TenantGuardianService_ValidatesInternalTenantImmutability_AndLogsSecurityEvents()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await using var db = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer" }
        );
        await db.Database.EnsureCreatedAsync();

        var internalTenant = BuildInternalTenant();
        var commercialTenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = "Ahly",
            Code = "AHLY",
            Kind = TenantKind.Customer,
            IsActive = true,
        };
        db.Tenants.AddRange(internalTenant, commercialTenant);
        await db.SaveChangesAsync();

        var audit = Substitute.For<IAuditService>();
        var guardian = new TenantGuardianService(
            db,
            NullLogger<TenantGuardianService>.Instance,
            audit
        );

        var delInternal = await guardian.ValidateTenantDeletion(internalTenant.Id);
        delInternal.IsFailure.Should().BeTrue();
        delInternal.Error.Type.Should().Be(ErrorType.Forbidden);

        var deactInternal = await guardian.ValidateTenantDeactivation(internalTenant.Id, false);
        deactInternal.IsFailure.Should().BeTrue();
        deactInternal.Error.Type.Should().Be(ErrorType.Forbidden);

        var permInternal = await guardian.ValidateTenantPermissionMutation(internalTenant.Id);
        permInternal.IsFailure.Should().BeTrue();
        permInternal.Error.Type.Should().Be(ErrorType.Forbidden);

        // Commercial tenant checks pass
        (await guardian.ValidateTenantDeletion(commercialTenant.Id))
            .IsSuccess.Should()
            .BeTrue();
        (await guardian.ValidateTenantDeactivation(commercialTenant.Id, false))
            .IsSuccess.Should()
            .BeTrue();
        (await guardian.ValidateTenantPermissionMutation(commercialTenant.Id))
            .IsSuccess.Should()
            .BeTrue();

        await audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.GuardianTenantDeleteBlocked,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.GuardianTenantDeactivateBlocked,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.GuardianTenantPermissionsBlocked,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }
}
