using AstraFlow.Assertions;
using Identity.Application.Abstractions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Seeding;

public sealed class RoleAndAdminSeederTests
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

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", null);

            // Act
            var act = async () =>
                await RoleAndAdminSeeder.SyncAsync(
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
                    "Initial SuperAdmin credentials must be configured via environment variable 'SCRIPE_SUPERADMIN_INITIAL_PASSWORD' or 'SeedDatabase:SuperAdminInitialPassword' when seeding a fresh production environment."
                );
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", priorEnv);
        }
    }

    [Fact]
    public async Task ProductionBootstrap_WhenPasswordInEnvironmentVariable_SeedsSuperAdminSafely()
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

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable(
                "SCRIPE_SUPERADMIN_INITIAL_PASSWORD",
                "ProdSecureSuperKey!99"
            );

            // Act
            await RoleAndAdminSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: config
            );

            // Assert
            var superAdmin = await context
                .Admins.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Username == "superadmin");

            superAdmin.Should().NotBeNull();
            superAdmin!.PasswordHash.Should().Be("HASHED::ProdSecureSuperKey!99");
            superAdmin.IsSuperAdmin.Should().BeTrue();
            superAdmin.IsProtected.Should().BeTrue();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", priorEnv);
        }
    }

    [Fact]
    public async Task ProductionBootstrap_WhenPasswordInConfiguration_SeedsSuperAdminSafely()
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
                    ["SeedDatabase:SuperAdminInitialPassword"] = "ConfiguredVaultSecret!2026",
                }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", null);

            // Act
            await RoleAndAdminSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: config
            );

            // Assert
            var superAdmin = await context
                .Admins.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Username == "superadmin");

            superAdmin.Should().NotBeNull();
            superAdmin!.PasswordHash.Should().Be("HASHED::ConfiguredVaultSecret!2026");
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", priorEnv);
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

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD");
        var priorAspEnv = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");

            // Act
            await RoleAndAdminSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: config
            );

            // Assert
            var superAdmin = await context
                .Admins.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Username == "superadmin");

            superAdmin.Should().NotBeNull();
            superAdmin!.PasswordHash.Should().Be("HASHED::P@ssw0rd");
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", priorEnv);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", priorAspEnv);
        }
    }

    [Fact]
    public async Task SubsequentSeeding_WhenSuperAdminAlreadyExists_DoesNotOverwriteExistingPassword()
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
                    ["SeedDatabase:SuperAdminInitialPassword"] = "InitialSecret1!",
                }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", null);

            // First seed creates the admin
            await RoleAndAdminSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: initialConfig
            );

            var firstPassAdmin = await context
                .Admins.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Username == "superadmin");
            firstPassAdmin.Should().NotBeNull();
            firstPassAdmin!.PasswordHash.Should().Be("HASHED::InitialSecret1!");

            // Second seed with DIFFERENT password configuration
            var secondConfig = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        ["SeedDatabase:SuperAdminInitialPassword"] = "DifferentSecret2!",
                    }
                )
                .Build();

            await RoleAndAdminSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: secondConfig
            );

            // Assert password was NOT overwritten
            var secondPassAdmin = await context
                .Admins.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Username == "superadmin");
            secondPassAdmin.Should().NotBeNull();
            secondPassAdmin!.PasswordHash.Should().Be("HASHED::InitialSecret1!");
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", priorEnv);
        }
    }

    [Fact]
    public async Task ProductionBootstrap_WhenPasswordConfiguredViaScripeEnvKeyInConfiguration_SeedsSuperAdminSafely()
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
                    ["SCRIPE_SUPERADMIN_INITIAL_PASSWORD"] = "KeyVaultViaEnvKey!777",
                }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", null);

            // Act
            await RoleAndAdminSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: config
            );

            // Assert
            var superAdmin = await context
                .Admins.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Username == "superadmin");

            superAdmin.Should().NotBeNull();
            superAdmin!.PasswordHash.Should().Be("HASHED::KeyVaultViaEnvKey!777");
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", priorEnv);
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
                    ["SeedDatabase:SuperAdminInitialPassword"] = "    ",
                }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", null);

            // Act
            var act = async () =>
                await RoleAndAdminSeeder.SyncAsync(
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
                    "Initial SuperAdmin credentials must be configured via environment variable 'SCRIPE_SUPERADMIN_INITIAL_PASSWORD' or 'SeedDatabase:SuperAdminInitialPassword' when seeding a fresh production environment."
                );
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", priorEnv);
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

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD");
        var priorAspEnv = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var priorDotnetEnv = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", null);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", null);

            // Act
            var act = async () =>
                await RoleAndAdminSeeder.SyncAsync(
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
                    "Initial SuperAdmin credentials must be configured via environment variable 'SCRIPE_SUPERADMIN_INITIAL_PASSWORD' or 'SeedDatabase:SuperAdminInitialPassword' when seeding a fresh production environment."
                );
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", priorEnv);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", priorAspEnv);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", priorDotnetEnv);
        }
    }

    [Fact]
    public async Task SubsequentSeeding_WhenSuperAdminHasCustomEmailAndUsername_DoesNotCollideOrOverwrite()
    {
        // Arrange
        var dbName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId: null,
            databaseName: dbName
        );
        var hasher = new SimpleTestPasswordHasher();

        // Pre-create admin with PlatformSuperAdminId but customized username and email
        var existingCustomAdmin = new Admin
        {
            Id = Core.Infrastructure.Architecture.DevSeedConstants.PlatformSuperAdminId,
            Username = "corp-admin-custom",
            Email = "corp-security@enterprise.com",
            PasswordHash = hasher.Hash("ExistingImmutablePassword!1"),
            FirstName = "Corporate",
            LastName = "Admin",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            TenantId = null,
            IsSuperAdmin = true,
            IsProtected = true,
            IsAccountActivated = true,
        };
        await context.Admins.AddAsync(existingCustomAdmin);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ASPNETCORE_ENVIRONMENT"] = "Production",
                    ["SeedDatabase:SuperAdminInitialPassword"] = "AttemptedOverwritePassword!99",
                }
            )
            .Build();

        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", null);

            // Act
            await RoleAndAdminSeeder.SyncAsync(
                context,
                hasher,
                allPermissions: new List<Permission>(),
                logger: NullLogger.Instance,
                ct: CancellationToken.None,
                permissionProviders: null,
                configuration: config
            );

            // Assert
            var loadedAdmin = await context
                .Admins.AsNoTracking()
                .FirstOrDefaultAsync(a =>
                    a.Id == Core.Infrastructure.Architecture.DevSeedConstants.PlatformSuperAdminId
                );

            loadedAdmin.Should().NotBeNull();
            loadedAdmin!.Username.Should().Be("corp-admin-custom");
            loadedAdmin.Email.Should().Be("corp-security@enterprise.com");
            loadedAdmin.PasswordHash.Should().Be("HASHED::ExistingImmutablePassword!1");

            // Ensure no duplicate 'superadmin' was created
            var count = await context.Admins.CountAsync();
            count.Should().Be(1);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", priorEnv);
        }
    }
}
