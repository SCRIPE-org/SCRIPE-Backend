using System.Reflection;
using API.Extensions;
using AstraFlow.Assertions;
using Compliance.Infrastructure;
using Compliance.Infrastructure.BackgroundJobs;
using Core.Application.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Services;
using Entitlements.Infrastructure;
using Entitlements.Infrastructure.BackgroundJobs;
using Hangfire;
using Identity.Infrastructure;
using Identity.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Quartz;

namespace API.IntegrationTests.BackgroundJobs;

public sealed class BackgroundJobRefactorTests
{
    [Fact]
    public void AllConcreteJobsAreRegisteredAsAutoRegisteredJobs()
    {
        var services = BuildMonolithServices("Native");
        using var provider = services.BuildServiceProvider();

        using var scope = provider.CreateScope();
        var registeredJobs = scope.ServiceProvider.GetServices<IAutoRegisteredJob>().ToList();
        var concreteJobTypes = GetConcreteJobTypes();

        registeredJobs.Select(j => j.GetType()).Should().BeEquivalentTo(concreteJobTypes);
    }

    [Fact]
    public void AutoRegisteredJobsHaveUniqueJobIds()
    {
        var services = BuildMonolithServices("Native");
        using var provider = services.BuildServiceProvider();

        using var scope = provider.CreateScope();
        var jobIds = scope
            .ServiceProvider.GetServices<IAutoRegisteredJob>()
            .Select(job => job.JobId)
            .ToList();

        jobIds.Should().OnlyHaveUniqueItems();
        jobIds.Should().HaveCount(GetConcreteJobTypes().Count);
    }

    [Theory]
    [InlineData("Native")]
    [InlineData("Hangfire")]
    [InlineData("Quartz")]
    public void BackgroundJobProviderConfigurationPathsAreAvailable(string provider)
    {
        var services = BuildMonolithServices(provider);

        services.Should().Contain(d => d.ServiceType == typeof(BackgroundJobsSettings));

        if (provider == "Native")
        {
            services
                .Should()
                .Contain(d =>
                    d.ServiceType == typeof(IHostedService)
                    && d.ImplementationType == typeof(NativeRecurringJobService)
                );
        }
        else if (provider == "Hangfire")
        {
            services.Should().Contain(d => d.ServiceType == typeof(IBackgroundJobClient));
            services.Should().Contain(d => d.ServiceType == typeof(IRecurringJobManager));
            services.Should().Contain(d => d.ServiceType == typeof(JobStorage));
        }
        else if (provider == "Quartz")
        {
            services.Should().Contain(d => d.ServiceType == typeof(ISchedulerFactory));
        }
    }

    [Fact]
    public void IdentityBackedCoreJobsAreOnlyRegisteredWhenIdentityModuleIsActive()
    {
        using var coreProvider = BuildCoreServices("Native").BuildServiceProvider();
        using var coreScope = coreProvider.CreateScope();

        var identityOnlyJobTypes = new[]
        {
            typeof(EmailProcessingJob),
            typeof(WebhookRetryJob),
            typeof(WebhookLogCleanupJob),
        };

        coreScope
            .ServiceProvider.GetServices<IAutoRegisteredJob>()
            .Select(job => job.GetType())
            .Should()
            .NotContain(jobType => identityOnlyJobTypes.Contains(jobType));

        using var identityProvider = BuildIdentityServices("Native").BuildServiceProvider();
        using var identityScope = identityProvider.CreateScope();

        identityScope
            .ServiceProvider.GetServices<IAutoRegisteredJob>()
            .Select(job => job.GetType())
            .Should()
            .Contain([
                typeof(EmailProcessingJob),
                typeof(WebhookRetryJob),
                typeof(WebhookLogCleanupJob),
            ]);
    }

    [Fact]
    public void HangfireWithUnsupportedProviderThrowsException()
    {
        var configuration = BuildConfiguration(
            "Hangfire",
            databaseProvider: "Sqlite",
            connectionString: "Data Source=test.db;"
        );

        var services = new ServiceCollection();

        services
            .Invoking(s => s.AddBackgroundJobsConfiguration(configuration))
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Hangfire provider cannot initialize persistent storage*");
    }

    [Theory]
    [InlineData("SqlServer", "Server=localhost;Database=TestDb;Trusted_Connection=True;")]
    [InlineData(
        "PostgreSql",
        "Host=localhost;Database=TestDb;Username=postgres;Password=postgres;"
    )]
    [InlineData("Oracle", "Data Source=//localhost:1521/XEPDB1;User Id=SCRIPE;Password=scripe;")]
    public void HangfireSupportsAllConfiguredDatabaseProviders(string dbProvider, string connStr)
    {
        var configuration = BuildConfiguration(
            "Hangfire",
            databaseProvider: dbProvider,
            connectionString: connStr
        );

        var services = new ServiceCollection();
        services.AddBackgroundJobsConfiguration(configuration);

        services.Should().Contain(d => d.ServiceType == typeof(JobStorage));
    }

    [Fact]
    public void ExplicitProviderOverridesLegacyUseHangfireForCoreEmailQueue()
    {
        var configuration = BuildConfiguration("Quartz", legacyUseHangfire: true);
        var services = new ServiceCollection();

        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddCoreInfrastructure(configuration);

        services
            .Single(d => d.ServiceType == typeof(IEmailQueue))
            .ImplementationType.Should()
            .Be(typeof(EmailQueue));
    }

    [Fact]
    public void DisabledJobOverrideIsHonoredBySettingsResolution()
    {
        var settings = new BackgroundJobsSettings
        {
            Jobs =
            {
                ["test-job"] = new RecurringJobSettings
                {
                    Enabled = false,
                    CronExpression = "0 9 * * *",
                },
            },
        };

        var method = typeof(BackgroundJobsConfiguration).GetMethod(
            "ResolveJobSettings",
            BindingFlags.NonPublic | BindingFlags.Static
        );

        method.Should().NotBeNull();
        var resolved = ((bool Enabled, string CronExpression))
            method!.Invoke(null, [settings, new TestJob()])!;

        resolved.Enabled.Should().BeFalse();
        resolved.CronExpression.Should().Be("0 9 * * *");
    }

    [Fact]
    public void BackgroundJobsConfigurationDoesNotUsePerJobHangfireRegistration()
    {
        var source = File.ReadAllText(
            FindRepoFile("src", "Host", "API", "Extensions", "BackgroundJobsConfiguration.cs")
        );

        source.Should().Contain("RecurringJob.AddOrUpdate<TJob>");
        source.Should().NotContain("RegisterModuleJobs");
        source.Should().NotContain("RecurringJob.AddOrUpdate<EmailJobProcessor>");
        source.Should().NotContain("RecurringJob.AddOrUpdate<OutboxCleanupJob>");
        source.Should().NotContain("RecurringJob.AddOrUpdate<ReportGenerationJob>");
    }

    private static ServiceCollection BuildMonolithServices(string backgroundJobsProvider)
    {
        var services = BuildIdentityServices(backgroundJobsProvider);
        services.AddEntitlementsModule(GetConfiguration(services));
        services.AddComplianceModule(GetConfiguration(services));

        return services;
    }

    private static ServiceCollection BuildIdentityServices(string backgroundJobsProvider)
    {
        var services = BuildCoreServices(backgroundJobsProvider);
        var environment = new TestHostEnvironment();
        services.AddSingleton<IHostEnvironment>(environment);
        services.AddIdentityModule(GetConfiguration(services), environment);

        return services;
    }

    private static ServiceCollection BuildCoreServices(string backgroundJobsProvider)
    {
        var configuration = BuildConfiguration(backgroundJobsProvider);

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddCoreInfrastructure(configuration);
        services.AddBackgroundJobsConfiguration(configuration);

        return services;
    }

    private static IConfiguration GetConfiguration(IServiceCollection services) =>
        services.Single(d => d.ServiceType == typeof(IConfiguration)).ImplementationInstance
            as IConfiguration
        ?? throw new InvalidOperationException("Test configuration was not registered.");

    private static IConfiguration BuildConfiguration(
        string backgroundJobsProvider,
        string databaseProvider = "SqlServer",
        string? connectionString = null,
        bool legacyUseHangfire = false
    )
    {
        connectionString ??=
            "Server=(localdb)\\MSSQLLocalDB;Database=ScripeBackgroundJobTests;Trusted_Connection=True;TrustServerCertificate=True;";

        return new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["BackgroundJobs:Enabled"] = "true",
                    ["BackgroundJobs:Provider"] = backgroundJobsProvider,
                    ["BackgroundJobs:UseHangfire"] = legacyUseHangfire.ToString(),
                    ["Database:Mode"] = "Single",
                    ["Database:Provider"] = databaseProvider,
                    ["Database:ConnectionString"] = connectionString,
                    ["Cache:Mode"] = "Memory",
                    ["EventBus:Provider"] = "Memory",
                    ["DistributedLock:Provider"] = "Memory",
                    ["Jwt:Secret"] = "test-secret-key-minimum-32-characters",
                    ["Email:Mode"] = "Dev",
                    ["Stripe:Enabled"] = "true",
                    ["PaymentGateways:DefaultGateway"] = "Stripe",
                }
            )
            .Build();
    }

    private static List<Type> GetConcreteJobTypes()
    {
        var assemblies = new[]
        {
            typeof(OutboxCleanupJob).Assembly,
            typeof(IdentitySoftDeleteCleanupJob).Assembly,
            typeof(SubscriptionReconciliationJob).Assembly,
            typeof(ComplianceSoftDeleteCleanupJob).Assembly,
        };

        return assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t =>
                typeof(IAutoRegisteredJob).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract
            )
            .Distinct()
            .OrderBy(t => t.FullName)
            .ToList();
    }

    private static string FindRepoFile(params string[] pathParts)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);

        while (current is not null)
        {
            var candidate = Path.Combine(new[] { current.FullName }.Concat(pathParts).ToArray());
            if (File.Exists(candidate))
                return candidate;

            current = current.Parent;
        }

        throw new FileNotFoundException($"Could not find repo file: {Path.Combine(pathParts)}");
    }

    private sealed class TestJob : IAutoRegisteredJob
    {
        public string JobId => "test-job";
        public string CronExpression => "* * * * *";

        public Task ExecuteAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "API.IntegrationTests";
        public string ContentRootPath { get; set; } = Directory.GetCurrentDirectory();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
