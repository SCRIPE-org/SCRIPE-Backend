using AstraFlow.Assertions;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Seeding;

[Collection("SeedingEnvironment")]
public sealed class ScripeInternalTenantSeederTests
{
    private sealed class SimpleTestPasswordHasher : IPasswordHasher
    {
        public string Hash(string password) => $"HASHED::{password}";

        public bool Verify(string password, string hash) => hash == Hash(password);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task NonDevelopmentFirstBoot_WithoutPassword_FailsClosed(string environmentName)
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?> { ["ASPNETCORE_ENVIRONMENT"] = environmentName }
                )
                .Build();

            Func<Task> act = () =>
                ScripeInternalTenantSeeder.SyncAsync(
                    ctx,
                    new SimpleTestPasswordHasher(),
                    config,
                    null,
                    NullLogger.Instance
                );

            await act.Should().ThrowAsync<InvalidOperationException>();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task ProductionFirstBoot_WhenEmailCollidesWithPlatformSuperAdminEmailCaseInsensitive_FailsClosed()
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        ["SeedDatabase:ScripeTenantAdminInitialPassword"] = "Complex!Pass2026#9",
                        ["SeedDatabase:ScripeTenantAdminEmail"] =
                            InternalTenantConstants.PlatformSuperAdminEmail.ToUpperInvariant(),
                    }
                )
                .Build();

            Func<Task> act = () =>
                ScripeInternalTenantSeeder.SyncAsync(
                    ctx,
                    new SimpleTestPasswordHasher(),
                    config,
                    null,
                    NullLogger.Instance
                );

            await act.Should().ThrowAsync<InvalidOperationException>();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task ProductionFirstBoot_WhenEmailMatchesExistingPlatformAdminEmail_FailsClosed()
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            await ctx.Users.AddAsync(
                new global::Identity.Domain.Entities.User
                {
                    Id = Guid.NewGuid(),
                    TenantId = null,
                    Username = "opsadmin",
                    Email = "ops@scripe.org",
                    PasswordHash = "HASHED::OpsSecret!2026",
                    IsSuperAdmin = false,
                    IsActive = true,
                    IsAccountActivated = true,
                    CreatedAt = DateTime.UtcNow,
                }
            );
            await ctx.SaveChangesAsync();
            ctx.ChangeTracker.Clear();

            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        ["SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD"] = "Complex!Pass2026#9",
                        ["SCRIPE_TENANT_ADMIN_EMAIL"] = "OPS@scripe.org",
                    }
                )
                .Build();

            Func<Task> act = () =>
                ScripeInternalTenantSeeder.SyncAsync(
                    ctx,
                    new SimpleTestPasswordHasher(),
                    config,
                    null,
                    NullLogger.Instance
                );

            await act.Should().ThrowAsync<InvalidOperationException>();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", priorEmail);
        }
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("missing-domain@")]
    [InlineData("@scripe.org")]
    [InlineData("bad domain@scripe.org")]
    [InlineData("no-tld@scripe")]
    public async Task ProductionFirstBoot_WhenEmailFormatInvalid_FailsClosed(string invalidEmail)
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        ["SeedDatabase:ScripeTenantAdminInitialPassword"] = "Complex!Pass2026#9",
                        ["SeedDatabase:ScripeTenantAdminEmail"] = invalidEmail,
                    }
                )
                .Build();

            Func<Task> act = () =>
                ScripeInternalTenantSeeder.SyncAsync(
                    ctx,
                    new SimpleTestPasswordHasher(),
                    config,
                    null,
                    NullLogger.Instance
                );

            await act.Should().ThrowAsync<InvalidOperationException>();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", priorEmail);
        }
    }

    [Theory]
    [InlineData("weak123")]
    [InlineData("Short1!Abcd")]
    [InlineData("alllowercase123!@")]
    [InlineData("ALLUPPERCASE123!@")]
    [InlineData("NoDigitsHere!@#$")]
    [InlineData("NoSpecialChar1234")]
    public async Task ProductionFirstBoot_WeakPassword_FailsClosed(string weakPassword)
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        ["SeedDatabase:ScripeTenantAdminInitialPassword"] = weakPassword,
                        ["SeedDatabase:ScripeTenantAdminEmail"] = "seif@scripe.org",
                    }
                )
                .Build();

            Func<Task> act = () =>
                ScripeInternalTenantSeeder.SyncAsync(
                    ctx,
                    new SimpleTestPasswordHasher(),
                    config,
                    null,
                    NullLogger.Instance
                );

            await act.Should().ThrowAsync<InvalidOperationException>();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task ProductionInitialProvisioning_WithValidSecretAndDefaultEmail_SeedsTenantSettingsRoleAdminAndLinkage()
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        ["SeedDatabase:ScripeTenantAdminInitialPassword"] = "Complex!Pass2026#9",
                    }
                )
                .Build();

            await ScripeInternalTenantSeeder.SyncAsync(
                ctx,
                new SimpleTestPasswordHasher(),
                config,
                null,
                NullLogger.Instance
            );

            var tenant = await ctx
                .Tenants.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
            tenant.Should().NotBeNull();
            tenant!.Id.Should().NotBe(Guid.Empty);
            tenant.Code.Should().Be(InternalTenantConstants.ScripeTenantCode);
            tenant.Name.Should().Be(InternalTenantConstants.ScripeTenantName);
            tenant.Kind.Should().Be(TenantKind.Internal);
            tenant.CountryCode.Should().Be("EG");
            tenant.TimeZone.Should().Be("Africa/Cairo");
            tenant.EditionName.Should().Be("scripe-internal");
            tenant.IsActive.Should().BeTrue();
            tenant.IsDeleted.Should().BeFalse();
            tenant.IsSuspended.Should().BeFalse();
            tenant.HierarchyLevel.Should().Be(0);
            tenant.HierarchyPath.Should().Be($"/{tenant.Id}/");

            var settings = await ctx
                .TenantSettings.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.TenantId == tenant.Id);
            settings.Should().NotBeNull();
            settings!.MaxAdmins.Should().Be(-1);
            settings.MaxRoles.Should().Be(-1);
            settings.MaxSubTenants.Should().Be(-1);

            var role = await ctx
                .Roles.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(r =>
                    r.TenantId == tenant.Id
                    && r.Code == InternalTenantConstants.ScripeTenantSuperAdminRoleCode
                );
            role.Should().NotBeNull();
            role!.IsTenantSuperAdmin.Should().BeTrue();
            role.IsSystem.Should().BeTrue();
            role.IsDeletable.Should().BeFalse();
            role.Priority.Should().Be(0);

            var admin = await ctx
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(a =>
                    a.TenantId == tenant.Id
                    && a.Username == InternalTenantConstants.ScripeTenantAdminUsername
                );
            admin.Should().NotBeNull();
            admin!.Id.Should().NotBe(Guid.Empty);
            admin.Id.Should().NotBe(tenant.Id);
            admin.Username.Should().Be(InternalTenantConstants.ScripeTenantAdminUsername);
            admin.Email.Should().Be(InternalTenantConstants.DefaultScripeTenantAdminEmail);
            admin.TenantId.Should().Be(tenant.Id);
            admin.IsSuperAdmin.Should().BeFalse();
            admin.IsProtected.Should().BeTrue();
            admin.IsLastSuperAdminInTenant.Should().BeTrue();
            admin.IsActive.Should().BeTrue();
            admin.IsAccountActivated.Should().BeTrue();
            admin.MustChangePassword.Should().BeTrue();
            admin.PasswordHash.Should().Be("HASHED::Complex!Pass2026#9");

            var adminRole = await ctx
                .AdminRoles.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(ar =>
                    ar.AdminId == admin.Id && ar.RoleId == role.Id && !ar.IsDeleted
                );
            adminRole.Should().NotBeNull();
            adminRole!.TenantId.Should().Be(tenant.Id);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task ProductionInitialProvisioning_FromEnvironmentVariables_UsesCustomEmailAndSecret()
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable(
                "SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD",
                "EnvVar!Secret2026#"
            );
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", "Founder@Scripe.Org");

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var hostEnv = Substitute.For<IHostEnvironment>();
            hostEnv.EnvironmentName.Returns(Environments.Production);

            await ScripeInternalTenantSeeder.SyncAsync(
                ctx,
                new SimpleTestPasswordHasher(),
                configuration: null,
                hostEnvironment: hostEnv,
                NullLogger.Instance
            );

            var tenant = await ctx
                .Tenants.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
            var admin = await ctx
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(a =>
                    a.TenantId == tenant.Id
                    && a.Username == InternalTenantConstants.ScripeTenantAdminUsername
                );
            admin.Email.Should().Be("founder@scripe.org");
            admin.PasswordHash.Should().Be("HASHED::EnvVar!Secret2026#");
            admin.MustChangePassword.Should().BeTrue();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task ProductionRestart_AfterBootstrapSecretsCleared_SucceedsPreservesAdminAndCustomFieldsAndRepairsStructuralState()
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", null);

            var dbName = Guid.NewGuid().ToString("N");
            await using (var firstCtx = IdentityTestDbContextFactory.Create(null, dbName))
            {
                var firstCfg = new ConfigurationBuilder()
                    .AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ASPNETCORE_ENVIRONMENT"] = "Production",
                            ["SeedDatabase:ScripeTenantAdminInitialPassword"] =
                                "Complex!Pass2026#9",
                            ["SeedDatabase:ScripeTenantAdminEmail"] = "seif@scripe.org",
                        }
                    )
                    .Build();

                await ScripeInternalTenantSeeder.SyncAsync(
                    firstCtx,
                    new SimpleTestPasswordHasher(),
                    firstCfg,
                    null,
                    NullLogger.Instance
                );

                // Simulate post-bootstrap operator rotation and custom tenant metadata, plus structural drift
                var tenant = await firstCtx
                    .Tenants.IgnoreQueryFilters()
                    .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
                var originalTenantId = tenant.Id;
                tenant.Description = "SCRIPE Internal Sovereign HQ";
                tenant.Address = "Cairo, Egypt";
                tenant.Kind = TenantKind.Customer;
                tenant.IsActive = false;
                tenant.IsDeleted = true;
                tenant.EditionName = null;

                var settings = await firstCtx
                    .TenantSettings.IgnoreQueryFilters()
                    .FirstAsync(s => s.TenantId == originalTenantId);
                settings.LogoUrl = "https://cdn.scripe.org/logo.svg";

                var admin = await firstCtx
                    .Users.IgnoreQueryFilters()
                    .FirstAsync(a =>
                        a.TenantId == originalTenantId
                        && a.Username == InternalTenantConstants.ScripeTenantAdminUsername
                    );
                var originalAdminId = admin.Id;
                admin.PasswordHash = "HASHED::RotatedUserPassword!2026";
                admin.Email = "seif.rotated@scripe.org";
                admin.MustChangePassword = false;

                await firstCtx.SaveChangesAsync();

                await using var restartCtx = IdentityTestDbContextFactory.Create(null, dbName);
                var restartCfg = new ConfigurationBuilder()
                    .AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        }
                    )
                    .Build();

                await ScripeInternalTenantSeeder.SyncAsync(
                    restartCtx,
                    new SimpleTestPasswordHasher(),
                    restartCfg,
                    null,
                    NullLogger.Instance
                );

                var reloadedTenant = await restartCtx
                    .Tenants.IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstAsync(t => t.Id == originalTenantId);
                reloadedTenant.Description.Should().Be("SCRIPE Internal Sovereign HQ");
                reloadedTenant.Address.Should().Be("Cairo, Egypt");
                reloadedTenant.Kind.Should().Be(TenantKind.Internal);
                reloadedTenant.IsActive.Should().BeTrue();
                reloadedTenant.IsDeleted.Should().BeFalse();
                reloadedTenant
                    .EditionName.Should()
                    .Be(InternalTenantConstants.ScripeInternalEditionName);

                var reloadedSettings = await restartCtx
                    .TenantSettings.IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstAsync(s => s.TenantId == originalTenantId);
                reloadedSettings.LogoUrl.Should().Be("https://cdn.scripe.org/logo.svg");

                var reloadedAdmin = await restartCtx
                    .Users.IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstAsync(a => a.Id == originalAdminId);
                reloadedAdmin.PasswordHash.Should().Be("HASHED::RotatedUserPassword!2026");
                reloadedAdmin.Email.Should().Be("seif.rotated@scripe.org");
                reloadedAdmin.MustChangePassword.Should().BeFalse();
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task DevelopmentFirstBoot_WithoutSecret_FallsBackToDefaultPasswordWithMustChangePasswordTrue()
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var devHost = Substitute.For<IHostEnvironment>();
            devHost.EnvironmentName.Returns(Environments.Development);

            await ScripeInternalTenantSeeder.SyncAsync(
                ctx,
                new SimpleTestPasswordHasher(),
                configuration: null,
                hostEnvironment: devHost,
                NullLogger.Instance
            );

            var tenant = await ctx
                .Tenants.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
            var admin = await ctx
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(a =>
                    a.TenantId == tenant.Id
                    && a.Username == InternalTenantConstants.ScripeTenantAdminUsername
                );
            admin.PasswordHash.Should().Be($"HASHED::{DevSeedConstants.DefaultPassword}");
            admin.MustChangePassword.Should().BeTrue();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task DevelopmentFirstBoot_WithExplicitPassword_SetsMustChangePasswordFalse()
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Development",
                        ["SeedDatabase:ScripeTenantAdminInitialPassword"] = "DevLocalSecret!1",
                    }
                )
                .Build();

            await ScripeInternalTenantSeeder.SyncAsync(
                ctx,
                new SimpleTestPasswordHasher(),
                config,
                null,
                NullLogger.Instance
            );

            var tenant = await ctx
                .Tenants.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
            var admin = await ctx
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(a =>
                    a.TenantId == tenant.Id
                    && a.Username == InternalTenantConstants.ScripeTenantAdminUsername
                );
            admin.PasswordHash.Should().Be("HASHED::DevLocalSecret!1");
            admin.MustChangePassword.Should().BeFalse();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task FollowedByRoleAndAdminSeeder_SyncsNonPlatformPermissionsAndAutoSubdomainForScripe()
    {
        var priorTenantPass = Environment.GetEnvironmentVariable(
            "SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD"
        );
        var priorSuperPass = Environment.GetEnvironmentVariable(
            "SCRIPE_SUPERADMIN_INITIAL_PASSWORD"
        );
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        ["SeedDatabase:ScripeTenantAdminInitialPassword"] = "Complex!Pass2026#9",
                        ["SeedDatabase:SuperAdminInitialPassword"] = "SuperComplex!Pass2026#9",
                    }
                )
                .Build();

            var tenantPerm = new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "crm_leads",
                Action = "view",
                RequiredModule = "CRM",
                PlatformOnly = false,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            };
            var platformPerm = new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "editions",
                Action = "manage",
                RequiredModule = "Entitlements",
                PlatformOnly = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            };
            await ctx.Permissions.AddRangeAsync(tenantPerm, platformPerm);
            await ctx.SaveChangesAsync();
            ctx.ChangeTracker.Clear();

            var hasher = new SimpleTestPasswordHasher();
            await ScripeInternalTenantSeeder.SyncAsync(
                ctx,
                hasher,
                config,
                null,
                NullLogger.Instance
            );
            await RoleAndAdminSeeder.SyncAsync(
                ctx,
                hasher,
                [tenantPerm, platformPerm],
                NullLogger.Instance,
                CancellationToken.None,
                permissionProviders: null,
                configuration: config
            );

            var scripeTenant = await ctx
                .Tenants.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);

            var scripeRole = await ctx
                .Roles.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(r =>
                    r.TenantId == scripeTenant.Id
                    && r.Code == InternalTenantConstants.ScripeTenantSuperAdminRoleCode
                );

            var rolePermIds = await ctx
                .RolePermissions.IgnoreQueryFilters()
                .Where(rp => rp.RoleId == scripeRole.Id && !rp.IsDeleted)
                .Select(rp => rp.PermissionId)
                .ToListAsync();

            rolePermIds.Should().Contain(tenantPerm.Id);
            rolePermIds.Should().NotContain(platformPerm.Id);

            var primaryDomain = await ctx
                .TenantDomains.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(td =>
                    td.TenantId == scripeTenant.Id
                    && td.Domain == InternalTenantConstants.ScripePrimarySubdomain
                );
            primaryDomain.Should().NotBeNull();
            primaryDomain!.IsPrimary.Should().BeTrue();
            primaryDomain.IsVerified.Should().BeTrue();
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                "SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD",
                priorTenantPass
            );
            Environment.SetEnvironmentVariable(
                "SCRIPE_SUPERADMIN_INITIAL_PASSWORD",
                priorSuperPass
            );
        }
    }

    [Fact]
    public async Task Restart_WhenEditionNameDrifted_RepairsEditionNameWhilePreservingCustomDisplayName()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var devConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["ASPNETCORE_ENVIRONMENT"] = "Development" }
            )
            .Build();

        await using (var initialCtx = IdentityTestDbContextFactory.Create(null, dbName))
        {
            await ScripeInternalTenantSeeder.SyncAsync(
                initialCtx,
                new SimpleTestPasswordHasher(),
                devConfig,
                null,
                NullLogger.Instance
            );

            var tenant = await initialCtx
                .Tenants.IgnoreQueryFilters()
                .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
            tenant.Name = "SCRIPE HQ";
            tenant.EditionName = "sports-enterprise";
            await initialCtx.SaveChangesAsync();
        }

        await using var restartCtx = IdentityTestDbContextFactory.Create(null, dbName);
        await ScripeInternalTenantSeeder.SyncAsync(
            restartCtx,
            new SimpleTestPasswordHasher(),
            devConfig,
            null,
            NullLogger.Instance
        );

        var repaired = await restartCtx
            .Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);

        repaired.EditionName.Should().Be(InternalTenantConstants.ScripeInternalEditionName);
        repaired.Name.Should().Be("SCRIPE HQ");
    }

    [Fact]
    public async Task Restart_WhenCountryCodeOrTimeZoneBlank_HealsEgyptAndCairoDefaultsIdempotently()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var devConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["ASPNETCORE_ENVIRONMENT"] = "Development" }
            )
            .Build();

        await using (var initialCtx = IdentityTestDbContextFactory.Create(null, dbName))
        {
            await ScripeInternalTenantSeeder.SyncAsync(
                initialCtx,
                new SimpleTestPasswordHasher(),
                devConfig,
                null,
                NullLogger.Instance
            );

            var tenant = await initialCtx
                .Tenants.IgnoreQueryFilters()
                .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
            tenant.CountryCode = null;
            tenant.TimeZone = "  ";
            await initialCtx.SaveChangesAsync();
        }

        await using var restartCtx = IdentityTestDbContextFactory.Create(null, dbName);
        await ScripeInternalTenantSeeder.SyncAsync(
            restartCtx,
            new SimpleTestPasswordHasher(),
            devConfig,
            null,
            NullLogger.Instance
        );

        var repaired = await restartCtx
            .Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);

        repaired.CountryCode.Should().Be(InternalTenantConstants.ScripeCountryCode);
        repaired.TimeZone.Should().Be(InternalTenantConstants.ScripeTimeZone);
    }

    [Fact]
    public async Task FollowedByRoleAndAdminSeeder_ExcludesPluginsAndMarketplaceFromScripeInternalPool_AndLocksSuperAdminRole()
    {
        var dbName = Guid.NewGuid().ToString("N");
        await using var ctx = IdentityTestDbContextFactory.Create(null, dbName);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ASPNETCORE_ENVIRONMENT"] = "Production",
                    ["SeedDatabase:ScripeTenantAdminInitialPassword"] = "Complex!Pass2026#9",
                    ["SeedDatabase:SuperAdminInitialPassword"] = "SuperComplex!Pass2026#9",
                }
            )
            .Build();

        var activeCrm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.leads",
            Action = "read",
            RequiredModule = "CRM",
            PlatformOnly = false,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        var pluginsPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "plugins_catalog",
            Action = "view",
            RequiredModule = "Plugins",
            PlatformOnly = false,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        var marketplacePerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "applistings",
            Action = "view",
            RequiredModule = "Marketplace",
            PlatformOnly = false,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        await ctx.Permissions.AddRangeAsync(activeCrm, pluginsPerm, marketplacePerm);
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        var hasher = new SimpleTestPasswordHasher();
        await ScripeInternalTenantSeeder.SyncAsync(ctx, hasher, config, null, NullLogger.Instance);
        await RoleAndAdminSeeder.SyncAsync(
            ctx,
            hasher,
            [activeCrm, pluginsPerm, marketplacePerm],
            NullLogger.Instance,
            CancellationToken.None,
            permissionProviders: null,
            configuration: config
        );

        var scripeTenant = await ctx
            .Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
        var scripeRole = await ctx
            .Roles.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstAsync(r =>
                r.TenantId == scripeTenant.Id
                && r.Code == InternalTenantConstants.ScripeTenantSuperAdminRoleCode
            );

        scripeRole.IsPermissionLocked.Should().BeTrue();
        scripeRole.DefaultLandingTarget.Should().Be("overview");

        var tenantPerms = await ctx
            .TenantPermissions.IgnoreQueryFilters()
            .Where(tp => tp.TenantId == scripeTenant.Id && !tp.IsDeleted)
            .Select(tp => tp.PermissionId)
            .ToListAsync();
        tenantPerms.Should().BeEquivalentTo([activeCrm.Id]);

        var rolePerms = await ctx
            .RolePermissions.IgnoreQueryFilters()
            .Where(rp => rp.RoleId == scripeRole.Id && !rp.IsDeleted)
            .Select(rp => rp.PermissionId)
            .ToListAsync();
        rolePerms.Should().BeEquivalentTo([activeCrm.Id]);
    }
}
