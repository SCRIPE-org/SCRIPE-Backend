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
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", null);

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
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task ProductionFirstBoot_WhenEmailCollidesWithPlatformSuperUserEmailCaseInsensitive_FailsClosed()
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        ["SeedDatabase:ScripeTenantUserInitialPassword"] = "Complex!Pass2026#9",
                        ["SeedDatabase:ScripeTenantUserEmail"] =
                            InternalTenantConstants.PlatformSuperUserEmail.ToUpperInvariant(),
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
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task ProductionFirstBoot_WhenEmailMatchesExistingPlatformUserEmail_FailsClosed()
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            await ctx.Users.AddAsync(
                new global::Identity.Domain.Entities.User
                {
                    Id = Guid.NewGuid(),
                    TenantId = null,
                    Username = "opsuser",
                    Email = "ops@scripe.org",
                    PasswordHash = "HASHED::OpsSecret!2026",
                    IsSuperUser = false,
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
                        ["SCRIPE_TENANT_USER_INITIAL_PASSWORD"] = "Complex!Pass2026#9",
                        ["SCRIPE_TENANT_USER_EMAIL"] = "OPS@scripe.org",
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
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", priorEmail);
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
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        ["SeedDatabase:ScripeTenantUserInitialPassword"] = "Complex!Pass2026#9",
                        ["SeedDatabase:ScripeTenantUserEmail"] = invalidEmail,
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
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", priorEmail);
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
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        ["SeedDatabase:ScripeTenantUserInitialPassword"] = weakPassword,
                        ["SeedDatabase:ScripeTenantUserEmail"] = "seif@scripe.org",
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
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task ProductionInitialProvisioning_WithValidSecretAndDefaultEmail_SeedsTenantSettingsRoleUserAndLinkage()
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        ["SeedDatabase:ScripeTenantUserInitialPassword"] = "Complex!Pass2026#9",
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
            settings!.MaxUsers.Should().Be(-1);
            settings.MaxRoles.Should().Be(-1);
            settings.MaxSubTenants.Should().Be(-1);

            var role = await ctx
                .Roles.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(r =>
                    r.TenantId == tenant.Id
                    && r.Code == InternalTenantConstants.ScripeTenantSuperUserRoleCode
                );
            role.Should().NotBeNull();
            role!.IsTenantSuperUser.Should().BeTrue();
            role.IsSystem.Should().BeTrue();
            role.IsDeletable.Should().BeFalse();
            role.Priority.Should().Be(0);

            var user = await ctx
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(a =>
                    a.TenantId == tenant.Id
                    && a.Username == InternalTenantConstants.ScripeTenantUsername
                );
            user.Should().NotBeNull();
            user!.Id.Should().NotBe(Guid.Empty);
            user.Id.Should().NotBe(tenant.Id);
            user.Username.Should().Be(InternalTenantConstants.ScripeTenantUsername);
            user.Email.Should().Be(InternalTenantConstants.DefaultScripeTenantUserEmail);
            user.TenantId.Should().Be(tenant.Id);
            user.IsSuperUser.Should().BeFalse();
            user.IsProtected.Should().BeTrue();
            user.IsLastSuperUserInTenant.Should().BeTrue();
            user.IsActive.Should().BeTrue();
            user.IsAccountActivated.Should().BeTrue();
            user.MustChangePassword.Should().BeTrue();
            user.PasswordHash.Should().Be("HASHED::Complex!Pass2026#9");

            var userRole = await ctx
                .UserRoles.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(ar =>
                    ar.UserId == user.Id && ar.RoleId == role.Id && !ar.IsDeleted
                );
            userRole.Should().NotBeNull();
            userRole!.TenantId.Should().Be(tenant.Id);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task ProductionInitialProvisioning_FromEnvironmentVariables_UsesCustomEmailAndSecret()
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable(
                "SCRIPE_TENANT_USER_INITIAL_PASSWORD",
                "EnvVar!Secret2026#"
            );
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", "Founder@Scripe.Org");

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
            var user = await ctx
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(a =>
                    a.TenantId == tenant.Id
                    && a.Username == InternalTenantConstants.ScripeTenantUsername
                );
            user.Email.Should().Be("founder@scripe.org");
            user.PasswordHash.Should().Be("HASHED::EnvVar!Secret2026#");
            user.MustChangePassword.Should().BeTrue();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task ProductionRestart_AfterBootstrapSecretsCleared_SucceedsPreservesUserAndCustomFieldsAndRepairsStructuralState()
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", null);

            var dbName = Guid.NewGuid().ToString("N");
            await using (var firstCtx = IdentityTestDbContextFactory.Create(null, dbName))
            {
                var firstCfg = new ConfigurationBuilder()
                    .AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ASPNETCORE_ENVIRONMENT"] = "Production",
                            ["SeedDatabase:ScripeTenantUserInitialPassword"] =
                                "Complex!Pass2026#9",
                            ["SeedDatabase:ScripeTenantUserEmail"] = "seif@scripe.org",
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

                var user = await firstCtx
                    .Users.IgnoreQueryFilters()
                    .FirstAsync(a =>
                        a.TenantId == originalTenantId
                        && a.Username == InternalTenantConstants.ScripeTenantUsername
                    );
                var originalUserId = user.Id;
                user.PasswordHash = "HASHED::RotatedUserPassword!2026";
                user.Email = "seif.rotated@scripe.org";
                user.MustChangePassword = false;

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

                var reloadedUser = await restartCtx
                    .Users.IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstAsync(a => a.Id == originalUserId);
                reloadedUser.PasswordHash.Should().Be("HASHED::RotatedUserPassword!2026");
                reloadedUser.Email.Should().Be("seif.rotated@scripe.org");
                reloadedUser.MustChangePassword.Should().BeFalse();
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task DevelopmentFirstBoot_WithoutSecret_FallsBackToDefaultPasswordWithMustChangePasswordTrue()
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", null);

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
            var user = await ctx
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(a =>
                    a.TenantId == tenant.Id
                    && a.Username == InternalTenantConstants.ScripeTenantUsername
                );
            user.PasswordHash.Should().Be($"HASHED::{DevSeedConstants.DefaultPassword}");
            user.MustChangePassword.Should().BeTrue();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task DevelopmentFirstBoot_WithExplicitPassword_SetsMustChangePasswordFalse()
    {
        var priorPass = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD");
        var priorEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Development",
                        ["SeedDatabase:ScripeTenantUserInitialPassword"] = "DevLocalSecret!1",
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
            var user = await ctx
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(a =>
                    a.TenantId == tenant.Id
                    && a.Username == InternalTenantConstants.ScripeTenantUsername
                );
            user.PasswordHash.Should().Be("HASHED::DevLocalSecret!1");
            user.MustChangePassword.Should().BeFalse();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", priorPass);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_EMAIL", priorEmail);
        }
    }

    [Fact]
    public async Task FollowedByRoleAndUserSeeder_SyncsNonPlatformPermissionsAndAutoSubdomainForScripe()
    {
        var priorTenantPass = Environment.GetEnvironmentVariable(
            "SCRIPE_TENANT_USER_INITIAL_PASSWORD"
        );
        var priorSuperPass = Environment.GetEnvironmentVariable(
            "SCRIPE_SUPERUSER_INITIAL_PASSWORD"
        );
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_USER_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);

            await using var ctx = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        ["SeedDatabase:ScripeTenantUserInitialPassword"] = "Complex!Pass2026#9",
                        ["SeedDatabase:SuperUserInitialPassword"] = "SuperComplex!Pass2026#9",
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
            await RoleAndUserSeeder.SyncAsync(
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
                    && r.Code == InternalTenantConstants.ScripeTenantSuperUserRoleCode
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
                "SCRIPE_TENANT_USER_INITIAL_PASSWORD",
                priorTenantPass
            );
            Environment.SetEnvironmentVariable(
                "SCRIPE_SUPERUSER_INITIAL_PASSWORD",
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
    public async Task FollowedByRoleAndUserSeeder_ExcludesPluginsAndMarketplaceFromScripeInternalPool_AndLocksSuperUserRole()
    {
        var dbName = Guid.NewGuid().ToString("N");
        await using var ctx = IdentityTestDbContextFactory.Create(null, dbName);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ASPNETCORE_ENVIRONMENT"] = "Production",
                    ["SeedDatabase:ScripeTenantUserInitialPassword"] = "Complex!Pass2026#9",
                    ["SeedDatabase:SuperUserInitialPassword"] = "SuperComplex!Pass2026#9",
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
        await RoleAndUserSeeder.SyncAsync(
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
                && r.Code == InternalTenantConstants.ScripeTenantSuperUserRoleCode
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
