using AstraFlow.Assertions;
using Core.Domain.ReferenceData;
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
using Xunit;

namespace Identity.Application.Tests.Seeding;

[Collection("SeedingEnvironment")]
public sealed class RoleAndUserSeederTests
{
    private sealed class SimpleTestPasswordHasher : IPasswordHasher
    {
        public string Hash(string password) => $"HASHED::{password}";

        public bool Verify(string password, string hash) => hash == Hash(password);
    }

    [Fact]
    public async Task ProductionBootstrap_WhenNoCredentialsConfigured_ThrowsActionableInvalidOperationException()
    {
        // Arrange
        var dbName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: dbName
        );
        var hasher = new SimpleTestPasswordHasher();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["ASPNETCORE_ENVIRONMENT"] = "Production" }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);

            // Act
            var act = async () =>
                await RoleAndUserSeeder.SyncAsync(
                    context,
                    hasher,
                    allPermissions: new List<Permission>(),
                    logger: NullLogger.Instance,
                    ct: CancellationToken.None,
                    permissionProviders: null,
                    configuration: config
                );

            // Assert
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(act);
            ex.Message.Should()
                .Contain(
                    "Initial SuperUser credentials must be configured via environment variable 'SCRIPE_SUPERUSER_INITIAL_PASSWORD' or 'SeedDatabase:SuperUserInitialPassword' when seeding a fresh production environment."
                );
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
        }
    }

    [Fact]
    public async Task ProductionBootstrap_WhenPasswordInEnvironmentVariable_SeedsSuperUserSafely()
    {
        // Arrange
        var dbName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: dbName
        );
        var hasher = new SimpleTestPasswordHasher();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["ASPNETCORE_ENVIRONMENT"] = "Production" }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable(
                "SCRIPE_SUPERUSER_INITIAL_PASSWORD",
                "ProdSecureSuperKey!99"
            );

            // Act
            await RoleAndUserSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: config
            );

            // Assert
            var superUser = await context
                .Users.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Username == "superadmin");

            superUser.Should().NotBeNull();
            superUser!.PasswordHash.Should().Be("HASHED::ProdSecureSuperKey!99");
            superUser.IsSuperUser.Should().BeTrue();
            superUser.IsProtected.Should().BeTrue();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
        }
    }

    [Fact]
    public async Task ProductionBootstrap_WhenPasswordInConfiguration_SeedsSuperUserSafely()
    {
        // Arrange
        var dbName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: dbName
        );
        var hasher = new SimpleTestPasswordHasher();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ASPNETCORE_ENVIRONMENT"] = "Production",
                    ["SeedDatabase:SuperUserInitialPassword"] = "ConfiguredVaultSecret!2026",
                }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);

            // Act
            await RoleAndUserSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: config
            );

            // Assert
            var superUser = await context
                .Users.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Username == "superadmin");

            superUser.Should().NotBeNull();
            superUser!.PasswordHash.Should().Be("HASHED::ConfiguredVaultSecret!2026");
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
        }
    }

    [Fact]
    public async Task DevelopmentBootstrap_WhenNoCredentialsConfigured_UsesSafeDevelopmentDefault()
    {
        // Arrange
        var dbName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: dbName
        );
        var hasher = new SimpleTestPasswordHasher();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["ASPNETCORE_ENVIRONMENT"] = "Development" }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        var priorAspEnv = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");

            // Act
            await RoleAndUserSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: config
            );

            // Assert
            var superUser = await context
                .Users.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Username == "superadmin");

            superUser.Should().NotBeNull();
            superUser!.PasswordHash.Should().Be("HASHED::P@ssw0rd");
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", priorAspEnv);
        }
    }

    [Fact]
    public async Task SubsequentSeeding_WhenSuperUserAlreadyExists_DoesNotOverwriteExistingPassword()
    {
        // Arrange
        var dbName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: dbName
        );
        var hasher = new SimpleTestPasswordHasher();

        var initialConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ASPNETCORE_ENVIRONMENT"] = "Production",
                    ["SeedDatabase:SuperUserInitialPassword"] = "InitialSecret1!",
                }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);

            // First seed creates the user
            await RoleAndUserSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: initialConfig
            );

            var firstPassUser = await context
                .Users.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Username == "superadmin");
            firstPassUser.Should().NotBeNull();
            firstPassUser!.PasswordHash.Should().Be("HASHED::InitialSecret1!");

            // Second seed with DIFFERENT password configuration
            var secondConfig = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        ["SeedDatabase:SuperUserInitialPassword"] = "DifferentSecret2!",
                    }
                )
                .Build();

            await RoleAndUserSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: secondConfig
            );

            // Assert password was NOT overwritten
            var secondPassUser = await context
                .Users.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Username == "superadmin");
            secondPassUser.Should().NotBeNull();
            secondPassUser!.PasswordHash.Should().Be("HASHED::InitialSecret1!");
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
        }
    }

    [Fact]
    public async Task ProductionBootstrap_WhenPasswordConfiguredViaScripeEnvKeyInConfiguration_SeedsSuperUserSafely()
    {
        // Arrange
        var dbName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: dbName
        );
        var hasher = new SimpleTestPasswordHasher();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ASPNETCORE_ENVIRONMENT"] = "Production",
                    ["SCRIPE_SUPERUSER_INITIAL_PASSWORD"] = "KeyVaultViaEnvKey!777",
                }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);

            // Act
            await RoleAndUserSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: config
            );

            // Assert
            var superUser = await context
                .Users.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Username == "superadmin");

            superUser.Should().NotBeNull();
            superUser!.PasswordHash.Should().Be("HASHED::KeyVaultViaEnvKey!777");
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
        }
    }

    [Fact]
    public async Task ProductionBootstrap_WhenPasswordIsWhitespaceOnly_ThrowsActionableInvalidOperationException()
    {
        // Arrange
        var dbName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: dbName
        );
        var hasher = new SimpleTestPasswordHasher();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ASPNETCORE_ENVIRONMENT"] = "Production",
                    ["SeedDatabase:SuperUserInitialPassword"] = "    ",
                }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);

            // Act
            var act = async () =>
                await RoleAndUserSeeder.SyncAsync(
                    context,
                    hasher,
                    allPermissions: new List<Permission>(),
                    logger: NullLogger.Instance,
                    ct: CancellationToken.None,
                    permissionProviders: null,
                    configuration: config
                );

            // Assert
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(act);
            ex.Message.Should()
                .Contain(
                    "Initial SuperUser credentials must be configured via environment variable 'SCRIPE_SUPERUSER_INITIAL_PASSWORD' or 'SeedDatabase:SuperUserInitialPassword' when seeding a fresh production environment."
                );
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
        }
    }

    [Fact]
    public async Task ProductionBootstrap_WhenHostEnvironmentIsProduction_ThrowsActionableInvalidOperationException()
    {
        // Arrange
        var dbName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: dbName
        );
        var hasher = new SimpleTestPasswordHasher();

        var hostEnv = Substitute.For<Microsoft.Extensions.Hosting.IHostEnvironment>();
        hostEnv.EnvironmentName.Returns("Production");

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        var priorAspEnv = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var priorDotnetEnv = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", null);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", null);

            // Act
            var act = async () =>
                await RoleAndUserSeeder.SyncAsync(
                    context,
                    hasher,
                    allPermissions: new List<Permission>(),
                    logger: NullLogger.Instance,
                    ct: CancellationToken.None,
                    permissionProviders: null,
                    configuration: null,
                    hostEnvironment: hostEnv
                );

            // Assert
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(act);
            ex.Message.Should()
                .Contain(
                    "Initial SuperUser credentials must be configured via environment variable 'SCRIPE_SUPERUSER_INITIAL_PASSWORD' or 'SeedDatabase:SuperUserInitialPassword' when seeding a fresh production environment."
                );
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", priorAspEnv);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", priorDotnetEnv);
        }
    }

    [Fact]
    public async Task SubsequentSeeding_WhenSuperUserHasCustomEmailAndUsername_DoesNotCollideOrOverwrite()
    {
        // Arrange
        var dbName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: dbName
        );
        var hasher = new SimpleTestPasswordHasher();

        // Pre-create protected superadmin with customized username and email
        var customSuperUserId = Guid.NewGuid();
        var existingCustomUser = new global::Identity.Domain.Entities.User
        {
            Id = customSuperUserId,
            Username = "corp-user-custom",
            Email = "corp-security@enterprise.com",
            PasswordHash = hasher.Hash("ExistingImmutablePassword!1"),
            FirstName = "Corporate",
            LastName = "User",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            TenantId = null,
            IsSuperUser = true,
            IsProtected = true,
            IsAccountActivated = true,
        };
        await context.Users.AddAsync(existingCustomUser);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ASPNETCORE_ENVIRONMENT"] = "Production",
                    ["SeedDatabase:SuperUserInitialPassword"] = "AttemptedOverwritePassword!99",
                }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);

            // Act
            await RoleAndUserSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: config
            );

            // Assert
            var loadedUser = await context
                .Users.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == customSuperUserId);

            loadedUser.Should().NotBeNull();
            loadedUser!.Username.Should().Be("corp-user-custom");
            loadedUser.Email.Should().Be("corp-security@enterprise.com");
            loadedUser.PasswordHash.Should().Be("HASHED::ExistingImmutablePassword!1");

            // Ensure no duplicate 'superadmin' was created
            var count = await context.Users.CountAsync();
            count.Should().Be(1);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
        }
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task NonDevelopmentBootstrap_WhenInitialCreationSucceeds_SetsMustChangePasswordTrue(
        string environmentName
    )
    {
        var dbName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(null, dbName);
        var hasher = new SimpleTestPasswordHasher();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ASPNETCORE_ENVIRONMENT"] = environmentName,
                    ["SeedDatabase:SuperUserInitialPassword"] = "ProdSecureSuperKey!99",
                }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);

            await RoleAndUserSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: config
            );

            var superUser = await context
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(a => a.Username == "superadmin");

            superUser.TenantId.Should().BeNull();
            superUser.MustChangePassword.Should().BeTrue();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
        }
    }

    [Theory]
    [InlineData("weak123")]
    [InlineData("Short1!Ab")]
    [InlineData("alllowercase123!@")]
    [InlineData("ALLUPPERCASE123!@")]
    [InlineData("NoDigitsHere!@#$")]
    [InlineData("NoSpecialChar1234")]
    public async Task ProductionBootstrap_WhenPasswordIsWeak_ThrowsInvalidOperationException(
        string weakPassword
    )
    {
        var dbName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(null, dbName);
        var hasher = new SimpleTestPasswordHasher();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ASPNETCORE_ENVIRONMENT"] = "Production",
                    ["SeedDatabase:SuperUserInitialPassword"] = weakPassword,
                }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);

            Func<Task> act = () =>
                RoleAndUserSeeder.SyncAsync(
                    context,
                    hasher,
                    allPermissions: new List<Permission>(),
                    logger: NullLogger.Instance,
                    ct: CancellationToken.None,
                    permissionProviders: null,
                    configuration: config
                );

            await act.Should().ThrowAsync<InvalidOperationException>();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
        }
    }

    [Fact]
    public async Task ProductionRestart_WhenSecretsClearedAfterInitialBootstrap_SucceedsAndPreservesState()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var hasher = new SimpleTestPasswordHasher();
        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);

            await using (var firstContext = IdentityTestDbContextFactory.Create(null, dbName))
            {
                var firstConfig = new ConfigurationBuilder()
                    .AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ASPNETCORE_ENVIRONMENT"] = "Production",
                            ["SeedDatabase:SuperUserInitialPassword"] = "InitialSuperSecret!2026",
                        }
                    )
                    .Build();

                await RoleAndUserSeeder.SyncAsync(
                    firstContext,
                    hasher,
                    allPermissions: new List<Permission>(),
                    logger: NullLogger.Instance,
                    ct: CancellationToken.None,
                    permissionProviders: null,
                    configuration: firstConfig
                );

                var created = await firstContext
                    .Users.IgnoreQueryFilters()
                    .FirstAsync(a => a.Username == "superadmin");
                created.MustChangePassword.Should().BeTrue();
                created.PasswordHash = hasher.Hash("RotatedSuperSecret!2026");
                created.MustChangePassword = false;
                await firstContext.SaveChangesAsync();
            }

            await using var restartContext = IdentityTestDbContextFactory.Create(null, dbName);
            var restartConfig = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?> { ["ASPNETCORE_ENVIRONMENT"] = "Production" }
                )
                .Build();

            await RoleAndUserSeeder.SyncAsync(
                restartContext,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: restartConfig
            );

            var reloaded = await restartContext
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(a => a.Username == "superadmin");
            reloaded.PasswordHash.Should().Be("HASHED::RotatedSuperSecret!2026");
            reloaded.MustChangePassword.Should().BeFalse();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
        }
    }

    [Fact]
    public async Task ProductionBootstrap_WhenTenantScopedUserUsesPlatformEmail_DoesNotCollideAndCreatesPlatformSuperUser()
    {
        var dbName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(null, dbName);
        var hasher = new SimpleTestPasswordHasher();

        var tenantId = Guid.NewGuid();
        await context.Tenants.AddAsync(
            new Tenant
            {
                Id = tenantId,
                Name = "Tenant Copy",
                Code = "TCOPY",
                Kind = TenantKind.Customer,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            }
        );
        var tenantScopedUser = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "tenant-copy-user",
            Email = InternalTenantConstants.PlatformSuperUserEmail,
            PasswordHash = hasher.Hash("TenantExisting!2026"),
            IsSuperUser = false,
            IsProtected = false,
            IsActive = true,
            IsAccountActivated = true,
            CreatedAt = DateTime.UtcNow,
        };
        await context.Users.AddAsync(tenantScopedUser);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ASPNETCORE_ENVIRONMENT"] = "Production",
                    ["SeedDatabase:SuperUserInitialPassword"] = "PlatformSuper!2026",
                }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);

            await RoleAndUserSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: config
            );

            var platformSuperUser = await context
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.TenantId == null && a.Username == "superadmin");
            platformSuperUser.Should().NotBeNull();
            platformSuperUser!.Email.Should().Be(InternalTenantConstants.PlatformSuperUserEmail);
            platformSuperUser.MustChangePassword.Should().BeTrue();

            var reloadedTenantUser = await context
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(a => a.Id == tenantScopedUser.Id);
            reloadedTenantUser.PasswordHash.Should().Be("HASHED::TenantExisting!2026");

            var tenantUserPlatformRoles = await context
                .UserRoles.IgnoreQueryFilters()
                .Where(ar => ar.UserId == tenantScopedUser.Id)
                .ToListAsync();
            tenantUserPlatformRoles.Should().BeEmpty();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
        }
    }

    [Fact]
    public async Task DevelopmentBootstrap_WhenExplicitPasswordConfigured_SetsMustChangePasswordFalse()
    {
        var dbName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(null, dbName);
        var hasher = new SimpleTestPasswordHasher();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ASPNETCORE_ENVIRONMENT"] = "Development",
                    ["SeedDatabase:SuperUserInitialPassword"] = "DevLocalPassword!1",
                }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);

            await RoleAndUserSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: config
            );

            var superUser = await context
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(a => a.Username == "superadmin");
            superUser.PasswordHash.Should().Be("HASHED::DevLocalPassword!1");
            superUser.MustChangePassword.Should().BeFalse();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
        }
    }
}
