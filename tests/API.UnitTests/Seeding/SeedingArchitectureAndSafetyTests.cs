using API.Extensions;
using AstraFlow.Assertions;
using Core.Application.Abstractions.Seeding;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Infrastructure.Persistence;
using Marketplace.Infrastructure.Persistence;
using Marketplace.Infrastructure.Providers;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Plugins.Infrastructure.Persistence;
using Venue.Infrastructure.Persistence;

namespace API.UnitTests.Seeding;

public sealed class SeedingArchitectureAndSafetyTests : IDisposable
{
    private readonly string? _prevAspEnv = Environment.GetEnvironmentVariable(
        "ASPNETCORE_ENVIRONMENT"
    );
    private readonly string? _prevDotnetEnv = Environment.GetEnvironmentVariable(
        "DOTNET_ENVIRONMENT"
    );
    private readonly string? _prevEnv = Environment.GetEnvironmentVariable("ENVIRONMENT");
    private readonly string? _prevModuleName = Environment.GetEnvironmentVariable("MODULE_NAME");
    private readonly int _prevExitCode = Environment.ExitCode;

    public SeedingArchitectureAndSafetyTests()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", null);
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", null);
        Environment.SetEnvironmentVariable("ENVIRONMENT", null);
        Environment.SetEnvironmentVariable("MODULE_NAME", null);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", _prevAspEnv);
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", _prevDotnetEnv);
        Environment.SetEnvironmentVariable("ENVIRONMENT", _prevEnv);
        Environment.SetEnvironmentVariable("MODULE_NAME", _prevModuleName);
        Environment.ExitCode = _prevExitCode;
    }

    private sealed class RecordingDevSeeder : IModuleDevDataSeeder
    {
        private readonly List<string> _log;

        public RecordingDevSeeder(string moduleName, int order, List<string> log)
        {
            ModuleName = moduleName;
            Order = order;
            _log = log;
        }

        public string ModuleName { get; }
        public int Order { get; }

        public Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
        {
            _log.Add($"{ModuleName}:{Order}");
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingModuleSeeder : IModuleSeeder
    {
        private readonly List<string> _log;
        private readonly Exception? _exception;

        public RecordingModuleSeeder(
            string moduleName,
            int order,
            List<string> log,
            Exception? exception = null
        )
        {
            ModuleName = moduleName;
            Order = order;
            _log = log;
            _exception = exception;
        }

        public string ModuleName { get; }
        public int Order { get; }

        public Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
        {
            _log.Add($"{ModuleName}:{Order}");
            if (_exception != null)
            {
                throw _exception;
            }
            return Task.CompletedTask;
        }
    }

    private static IHostEnvironment CreateHostEnvironment(string environmentName)
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(environmentName);
        return env;
    }

    private static ServiceProvider BuildSeederServiceProvider(
        string environmentName,
        Dictionary<string, string?>? configValues = null,
        IEnumerable<IModuleSeeder>? moduleSeeders = null,
        IEnumerable<IModuleDevDataSeeder>? devSeeders = null
    )
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(configValues ?? new Dictionary<string, string?>())
            .Build();

        var hostEnv = CreateHostEnvironment(environmentName);
        services.AddSingleton(new RlsDbContextRegistration("Core", typeof(CoreDbContext)));
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton(hostEnv);
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddLogging();

        var dbName = Guid.NewGuid().ToString("N");
        var identityOptions = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        services.AddScoped<IdentityDbContext>(_ => new SqlServerIdentityDbContext(
            identityOptions,
            new DatabaseOptions()
        ));
        services.AddScoped<IPasswordHasher>(_ => Substitute.For<IPasswordHasher>());

        if (moduleSeeders != null)
        {
            foreach (var s in moduleSeeders)
            {
                services.AddSingleton(s);
            }
        }

        if (devSeeders != null)
        {
            foreach (var s in devSeeders)
            {
                services.AddScoped(_ => s);
            }
        }

        services.AddSingleton<DevDataSeederRunner>();
        services.AddSingleton<DatabaseSeeder>();

        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("production")]
    [InlineData("Prod")]
    [InlineData("Staging")]
    [InlineData("")]
    public async Task DevDataSeederRunner_RejectsProductionAndUnauthorizedEnvironments_WithoutExecutingSeeders(
        string environmentName
    )
    {
        var executed = new List<string>();
        await using var sp = BuildSeederServiceProvider(
            environmentName,
            devSeeders: [new RecordingDevSeeder("Identity", 10, executed)]
        );
        var runner = sp.GetRequiredService<DevDataSeederRunner>();

        var act = async () => await runner.RunDevSeedersAsync();

        await act.Should().ThrowAsync<InvalidOperationException>();
        executed.Should().BeEmpty();
    }

    [Fact]
    public async Task DevDataSeederRunner_RejectsWhenEnvironmentVariableIsProductionEvenIfHostEnvIsDevelopment()
    {
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Production");
        var executed = new List<string>();
        await using var sp = BuildSeederServiceProvider(
            "Development",
            devSeeders: [new RecordingDevSeeder("Identity", 10, executed)]
        );
        var runner = sp.GetRequiredService<DevDataSeederRunner>();

        var act = async () => await runner.RunDevSeedersAsync();

        await act.Should().ThrowAsync<InvalidOperationException>();
        executed.Should().BeEmpty();
    }

    [Fact]
    public async Task DevDataSeederRunner_RejectsWhenConflictingSignalIsUnauthorizedEvenIfHostEnvIsDevelopment()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Staging");
        var executed = new List<string>();
        await using var sp = BuildSeederServiceProvider(
            "Development",
            devSeeders: [new RecordingDevSeeder("Identity", 10, executed)]
        );
        var runner = sp.GetRequiredService<DevDataSeederRunner>();

        var act = async () => await runner.RunDevSeedersAsync();

        await act.Should().ThrowAsync<InvalidOperationException>();
        executed.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Local")]
    [InlineData("UAT")]
    [InlineData("Testing")]
    public async Task DevDataSeederRunner_AllowsAuthorizedNonProductionEnvironments(
        string environmentName
    )
    {
        var executed = new List<string>();
        await using var sp = BuildSeederServiceProvider(
            environmentName,
            devSeeders:
            [
                new RecordingDevSeeder("CRM", 85, executed),
                new RecordingDevSeeder("Identity", 10, executed),
                new RecordingDevSeeder("CatalogPricing", 80, executed),
            ]
        );
        var runner = sp.GetRequiredService<DevDataSeederRunner>();

        await runner.RunDevSeedersAsync();

        executed.Should().ContainInOrder("Identity:10", "CatalogPricing:80", "CRM:85");
    }

    [Theory]
    [InlineData("--seed-dev")]
    [InlineData("--seed-dev=Identity")]
    public async Task DatabaseSeeder_InProduction_BlocksCliDevSeedFlags(string cliFlag)
    {
        var executedDev = new List<string>();
        var executedProd = new List<string>();
        await using var sp = BuildSeederServiceProvider(
            "Production",
            configValues: new Dictionary<string, string?>
            {
                ["SeedDatabase:Enabled"] = "false",
                ["SeedDatabase:SuperUserInitialPassword"] = "ProdSecure!2026",
            },
            moduleSeeders: [new RecordingModuleSeeder("Venue", 100, executedProd)],
            devSeeders: [new RecordingDevSeeder("Identity", 10, executedDev)]
        );
        var seeder = sp.GetRequiredService<DatabaseSeeder>();

        var act = async () => await seeder.ExecuteAsync(["--seed", cliFlag]);

        await act.Should().ThrowAsync<InvalidOperationException>();
        executedDev.Should().BeEmpty();
        executedProd.Should().BeEmpty();
    }

    [Theory]
    [InlineData("SeedDatabase:SeedDevData")]
    [InlineData("SeedDatabase:IncludeDevData")]
    public async Task DatabaseSeeder_InProduction_BlocksConfigDevSeedOverridesEvenWhenSeedingDisabled(
        string configKey
    )
    {
        var executedDev = new List<string>();
        await using var sp = BuildSeederServiceProvider(
            "Production",
            configValues: new Dictionary<string, string?>
            {
                ["SeedDatabase:Enabled"] = "false",
                [configKey] = "true",
            },
            devSeeders: [new RecordingDevSeeder("Identity", 10, executedDev)]
        );
        var seeder = sp.GetRequiredService<DatabaseSeeder>();

        var act = async () => await seeder.ExecuteAsync(Array.Empty<string>());

        await act.Should().ThrowAsync<InvalidOperationException>();
        executedDev.Should().BeEmpty();
    }

    [Fact]
    public async Task DatabaseSeeder_WhenStartupSeedingDisabled_SkipsAllSeedingAndMigrations()
    {
        var executedProd = new List<string>();
        var executedDev = new List<string>();
        await using var sp = BuildSeederServiceProvider(
            "Production",
            configValues: new Dictionary<string, string?>
            {
                ["SeedDatabase:Enabled"] = "false",
                ["SeedDatabase:SeedDevData"] = "false",
            },
            moduleSeeders: [new RecordingModuleSeeder("Venue", 100, executedProd)],
            devSeeders: [new RecordingDevSeeder("Identity", 10, executedDev)]
        );
        var seeder = sp.GetRequiredService<DatabaseSeeder>();

        await seeder.ExecuteAsync(Array.Empty<string>());

        executedProd.Should().BeEmpty();
        executedDev.Should().BeEmpty();
    }

    [Fact]
    public async Task DatabaseSeeder_ModuleSeederFailure_PropagatesAndStopsSubsequentSeeders()
    {
        var executedProd = new List<string>();
        var executedDev = new List<string>();
        await using var sp = BuildSeederServiceProvider(
            "Development",
            configValues: new Dictionary<string, string?>
            {
                ["SeedDatabase:Enabled"] = "true",
                ["SeedDatabase:SeedDevData"] = "true",
            },
            moduleSeeders:
            [
                new RecordingModuleSeeder("Entitlements", 10, executedProd),
                new RecordingModuleSeeder(
                    "Compliance",
                    20,
                    executedProd,
                    new InvalidOperationException("Simulated migration failure")
                ),
                new RecordingModuleSeeder("Venue", 100, executedProd),
            ],
            devSeeders: [new RecordingDevSeeder("Identity", 10, executedDev)]
        );
        var seeder = sp.GetRequiredService<DatabaseSeeder>();

        var act = async () => await seeder.ExecuteAsync(["--seed", "--seed-dev"]);

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*Simulated migration failure*");
        executedProd.Should().ContainInOrder("Entitlements:10", "Compliance:20");
        executedProd.Should().NotContain("Venue:100");
        executedDev.Should().BeEmpty();
    }

    [Fact]
    public async Task DatabaseSeeder_TargetedModuleSeed_ExecutesOnlyIntendedModule()
    {
        var executedProd = new List<string>();
        var executedDev = new List<string>();
        await using var sp = BuildSeederServiceProvider(
            "Development",
            configValues: new Dictionary<string, string?> { ["SeedDatabase:Enabled"] = "true" },
            moduleSeeders:
            [
                new RecordingModuleSeeder("Entitlements", 10, executedProd),
                new RecordingModuleSeeder("CRM", 100, executedProd),
                new RecordingModuleSeeder("Venue", 100, executedProd),
            ],
            devSeeders:
            [
                new RecordingDevSeeder("Identity", 10, executedDev),
                new RecordingDevSeeder("CRM", 85, executedDev),
                new RecordingDevSeeder("Venue", 50, executedDev),
            ]
        );
        var seeder = sp.GetRequiredService<DatabaseSeeder>();

        await seeder.ExecuteAsync(["--seed", "--seed-module=CRM"]);

        executedProd.Should().Equal("CRM:100");
        executedDev.Should().BeEmpty();

        executedProd.Clear();
        await seeder.ExecuteAsync(["--seed", "--seed-module=CRM", "--seed-dev"]);
        executedProd.Should().Equal("CRM:100");
        executedDev.Should().Equal("CRM:85");
    }

    [Fact]
    public async Task UpdateSeed_RegisteredContextWithoutSeeders_DoesNotExpandScope()
    {
        var executed = new List<string>();
        await using var sp = BuildSeederServiceProvider(
            "Development",
            moduleSeeders: [new RecordingModuleSeeder("CRM", 10, executed)],
            devSeeders: [new RecordingDevSeeder("CRM", 20, executed)]
        );
        var seeder = sp.GetRequiredService<DatabaseSeeder>();
        await seeder.ExecuteAsync([
            "--seed",
            "--seed-after-update",
            "--seed-module=Core",
            "--seed-dev",
        ]);
        var unknown = async () =>
            await seeder.ExecuteAsync(["--seed", "--seed-after-update", "--seed-module=Typo"]);
        await unknown.Should().ThrowAsync<InvalidOperationException>();
        executed.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateSeed_UatRequiresExplicitDevSelection()
    {
        var executed = new List<string>();
        await using var sp = BuildSeederServiceProvider(
            "UAT",
            configValues: new Dictionary<string, string?> { ["SeedDatabase:SeedDevData"] = "true" },
            moduleSeeders: [new RecordingModuleSeeder("CRM", 10, executed)],
            devSeeders: [new RecordingDevSeeder("CRM", 20, executed)]
        );
        var seeder = sp.GetRequiredService<DatabaseSeeder>();
        await seeder.ExecuteAsync(["--seed", "--seed-after-update", "--seed-module=CRM"]);
        executed.Should().Equal("CRM:10");
        executed.Clear();
        await seeder.ExecuteAsync([
            "--seed",
            "--seed-after-update",
            "--seed-module=CRM",
            "--seed-dev",
        ]);
        executed.Should().Equal("CRM:10", "CRM:20");
    }

    [Fact]
    public async Task UpdateSeed_ProductionRunsOnlySelectedSystemSeeder()
    {
        var executed = new List<string>();
        await using var sp = BuildSeederServiceProvider(
            "Production",
            moduleSeeders: [new RecordingModuleSeeder("CRM", 10, executed)],
            devSeeders: [new RecordingDevSeeder("CRM", 20, executed)]
        );
        var seeder = sp.GetRequiredService<DatabaseSeeder>();
        await seeder.ExecuteAsync(["--seed", "--seed-after-update", "--seed-module=CRM"]);
        var forbidden = async () =>
            await seeder.ExecuteAsync([
                "--seed",
                "--seed-after-update",
                "--seed-module=CRM",
                "--seed-dev",
            ]);
        await forbidden.Should().ThrowAsync<InvalidOperationException>();
        executed.Should().Equal("CRM:10");
    }

    [Fact]
    public async Task DatabaseSeeder_UnknownTargetModule_ThrowsInvalidOperationException()
    {
        var executedProd = new List<string>();
        await using var sp = BuildSeederServiceProvider(
            "Development",
            moduleSeeders: [new RecordingModuleSeeder("CRM", 100, executedProd)]
        );
        var seeder = sp.GetRequiredService<DatabaseSeeder>();

        var act = async () => await seeder.ExecuteAsync(["--seed", "--seed-module=DoesNotExist"]);

        await act.Should().ThrowAsync<InvalidOperationException>();
        executedProd.Should().BeEmpty();
    }

    [Fact]
    public async Task DatabaseSeeder_SeedResetFlag_FailsClosed()
    {
        await using var sp = BuildSeederServiceProvider("Development");
        var seeder = sp.GetRequiredService<DatabaseSeeder>();

        var act = async () => await seeder.ExecuteAsync(["--seed", "--seed-reset"]);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task SeedingExtensions_ExecuteCliSeedModeAsync_SetsNonZeroExitCodeOnFailure_AndZeroOnSuccess()
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = "Production", Args = [] }
        );
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["SeedDatabase:Enabled"] = "false",
                ["SeedDatabase:SuperUserInitialPassword"] = "ProdSecure!2026",
            }
        );

        var dbName = Guid.NewGuid().ToString("N");
        var identityOptions = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        builder.Services.AddScoped<IdentityDbContext>(_ => new SqlServerIdentityDbContext(
            identityOptions,
            new DatabaseOptions()
        ));
        builder.Services.AddScoped<IPasswordHasher>(_ => Substitute.For<IPasswordHasher>());
        builder.Services.AddSingleton<DevDataSeederRunner>();
        builder.Services.AddSingleton<DatabaseSeeder>();

        var failingApp = builder.Build();
        var abortedBeforeDbInit = await failingApp.AbortIfUnsafeCliSeedingAsync([
            "--seed",
            "--seed-dev",
        ]);
        abortedBeforeDbInit.Should().BeTrue();
        Environment.ExitCode.Should().Be(1);

        var builder3 = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = "Production", Args = [] }
        );
        builder3.Configuration.Sources.Clear();
        builder3.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["SeedDatabase:Enabled"] = "false",
                ["SeedDatabase:SuperUserInitialPassword"] = "ProdSecure!2026",
            }
        );
        var failingApp2 = builder3.Build();
        var handledFailure = await failingApp2.ExecuteCliSeedModeAsync(["--seed", "--seed-dev"]);
        handledFailure.Should().BeTrue();
        Environment.ExitCode.Should().Be(1);

        // Success case: non-CLI mode returns false
        var builder2 = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = "Development", Args = [] }
        );
        builder2.Configuration.Sources.Clear();
        builder2.Services.AddScoped<IdentityDbContext>(_ => new SqlServerIdentityDbContext(
            identityOptions,
            new DatabaseOptions()
        ));
        builder2.Services.AddScoped<IPasswordHasher>(_ => Substitute.For<IPasswordHasher>());
        builder2.Services.AddSingleton<DevDataSeederRunner>();
        builder2.Services.AddSingleton<DatabaseSeeder>();

        var normalApp = builder2.Build();
        var handledNormal = await normalApp.ExecuteCliSeedModeAsync(Array.Empty<string>());
        handledNormal.Should().BeFalse();
        await normalApp.DisposeAsync();
    }

    [Fact]
    public void HostDiRegistration_All19Modules_HaveSingleSeedingHostedService_NormalizedLifetimes_AndUniqueDevOrders()
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = "Development", Args = [] }
        );
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Database:Mode"] = "Single",
                ["Database:Provider"] = "PostgreSql",
                ["Database:ConnectionString"] =
                    "Host=localhost;Port=5432;Database=SCRIPE_TEST;Username=postgres;Password=postgres;",
                ["Jwt:Secret"] = "test-jwt-secret-key-at-least-32-chars-long!",
                ["IdEncryption:Key"] = "test-id-encryption-key-at-least-32-chars!",
                ["Email:Provider"] = "Dev",
                ["Email:Mode"] = "Dev",
                ["BackgroundJobs:Enabled"] = "false",
                ["Cache:Mode"] = "Memory",
                ["EventBus:Provider"] = "InProcess",
            }
        );

        builder.RegisterCoreServices();
        builder.RegisterModules();

        // 1. Only DatabaseSeeder may be registered as a seeding IHostedService (zero duplicate startup seeders)
        var hostedServices = builder
            .Services.Where(sd => sd.ServiceType == typeof(IHostedService))
            .ToList();

        var seedingHostedTypes = hostedServices
            .Select(sd => sd.ImplementationType?.Name ?? sd.ServiceType.Name)
            .Where(n => n.Contains("Seeder", StringComparison.OrdinalIgnoreCase))
            .ToList();

        // Factory-based IHostedService registrations (like AddSingleton<IHostedService>(sp => sp.GetRequiredService<DatabaseSeeder>()))
        // don't set ImplementationType, so verify via actual built container:
        using var sp = builder.Services.BuildServiceProvider();
        var resolvedHosted = sp.GetServices<IHostedService>().ToList();
        var seedingHostedInstances = resolvedHosted
            .Where(h => h.GetType().Name.Contains("Seeder", StringComparison.OrdinalIgnoreCase))
            .ToList();

        seedingHostedInstances.Should().ContainSingle();
        seedingHostedInstances[0].GetType().Should().Be(typeof(DatabaseSeeder));

        // 2. Verify all 21 module seeders (Core + 20 domain modules) and none implement IHostedService
        var moduleSeeders = sp.GetServices<IModuleSeeder>().ToList();
        moduleSeeders.Should().HaveCount(21);
        foreach (var ms in moduleSeeders)
        {
            (ms is IHostedService)
                .Should()
                .BeFalse(
                    $"module seeder {ms.GetType().Name} must be orchestrated solely by DatabaseSeeder"
                );
        }

        // 3. Verify IModuleSeeder contract no longer exposes redundant SeedDevAsync
        typeof(IModuleSeeder).GetMethod("SeedDevAsync").Should().BeNull();

        // 4. Verify all active IModuleDevDataSeeder registrations are Scoped (no Singleton drift) and have unique Orders
        var devSeederDescriptors = builder
            .Services.Where(sd => sd.ServiceType == typeof(IModuleDevDataSeeder))
            .ToList();

        // 18 active modules (Plugins is business-deferred; Marketplace is enabled)
        devSeederDescriptors.Should().HaveCount(18);
        devSeederDescriptors.Should().OnlyContain(sd => sd.Lifetime == ServiceLifetime.Scoped);

        using var scope = sp.CreateScope();
        var devSeeders = scope
            .ServiceProvider.GetServices<IModuleDevDataSeeder>()
            .OrderBy(s => s.Order)
            .ThenBy(s => s.ModuleName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        devSeeders.Select(s => s.Order).Distinct().Should().HaveCount(devSeeders.Count);
        devSeeders.Select(s => s.ModuleName).Should().Contain("Marketplace");
        devSeeders.Select(s => s.ModuleName).Should().NotContain("Plugins");
    }

    [Fact]
    public async Task MarketplaceModuleSeeder_RespectsDeferredStatus_AndSeedsOnlyWhenActive()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<SqlServerMarketplaceDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        // 1. Deferred (no IModulePermissionProvider registered for Marketplace)
        var deferredServices = new ServiceCollection();
        deferredServices.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        deferredServices.AddScoped<MarketplaceDbContext>(_ => new SqlServerMarketplaceDbContext(
            options,
            new DatabaseOptions()
        ));
        await using (var sp = deferredServices.BuildServiceProvider())
        {
            var seeder = new MarketplaceModuleSeeder();
            await seeder.SeedAsync(sp);

            await using var verify = new SqlServerMarketplaceDbContext(
                options,
                new DatabaseOptions()
            );
            (await verify.AppCategories.CountAsync()).Should().Be(0);
            (await verify.MarketplaceCommissionSettings.CountAsync()).Should().Be(0);
        }

        // 2. Active (IModulePermissionProvider registered for Marketplace)
        var activeServices = new ServiceCollection();
        activeServices.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        activeServices.AddSingleton<IModulePermissionProvider, MarketplacePermissionProvider>();
        activeServices.AddScoped<MarketplaceDbContext>(_ => new SqlServerMarketplaceDbContext(
            options,
            new DatabaseOptions()
        ));
        await using (var sp = activeServices.BuildServiceProvider())
        {
            var seeder = new MarketplaceModuleSeeder();
            await seeder.SeedAsync(sp);

            await using var verify = new SqlServerMarketplaceDbContext(
                options,
                new DatabaseOptions()
            );
            (await verify.AppCategories.CountAsync()).Should().BeGreaterThan(0);
            (await verify.MarketplaceCommissionSettings.CountAsync()).Should().Be(1);
        }
    }

    [Fact]
    public void LegacyOrphanedSeeders_HaveBeenRemoved()
    {
        typeof(Entitlements.Infrastructure.DependencyInjection)
            .Assembly.GetType("Entitlements.Infrastructure.Persistence.Seeding.SubscriptionSeeder")
            .Should()
            .BeNull();

        typeof(Identity.Infrastructure.DependencyInjection)
            .Assembly.GetType("Identity.Infrastructure.Persistence.Seeding.DevSeeder")
            .Should()
            .BeNull();
    }

    [Fact]
    public async Task DatabaseSeeder_AndModuleSeeders_WhenRelationalMigrationFails_PropagateExceptions()
    {
        const string unreachablePg =
            "Host=127.0.0.1;Port=1;Database=scripe_unreachable;Username=scripe;Password=scripe;Timeout=1";

        // 1. DatabaseSeeder must propagate relational migration failures (not swallow)
        var identityOptions = new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
            .UseNpgsql(unreachablePg)
            .Options;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IHostEnvironment>(CreateHostEnvironment("Development"));
        services.AddScoped<IdentityDbContext>(_ => new PostgreSqlIdentityDbContext(
            identityOptions,
            new DatabaseOptions()
        ));
        services.AddScoped<IPasswordHasher>(_ => Substitute.For<IPasswordHasher>());
        services.AddSingleton<DevDataSeederRunner>();
        services.AddSingleton<DatabaseSeeder>();

        await using (var sp = services.BuildServiceProvider())
        {
            var seeder = sp.GetRequiredService<DatabaseSeeder>();
            var act = async () => await seeder.ExecuteAsync(["--seed"]);
            await act.Should().ThrowAsync<Npgsql.NpgsqlException>();
        }

        // 2. Module seeders (e.g. VenueModuleSeeder) must propagate relational migration failures (not swallow)
        var venueOptions = new DbContextOptionsBuilder<PostgreSqlVenueDbContext>()
            .UseNpgsql(unreachablePg)
            .Options;

        var venueServices = new ServiceCollection();
        venueServices.AddLogging();
        venueServices.AddScoped<VenueDbContext>(_ => new PostgreSqlVenueDbContext(
            venueOptions,
            new DatabaseOptions()
        ));

        await using (var vsp = venueServices.BuildServiceProvider())
        {
            var venueSeeder = new VenueModuleSeeder();
            var act = async () => await venueSeeder.SeedAsync(vsp);
            await act.Should().ThrowAsync<Npgsql.NpgsqlException>();
        }
    }
}
