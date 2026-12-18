using System.Collections.Concurrent;
using API.Extensions;
using AstraFlow.Assertions;
using Core.Infrastructure.Database;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SportsCore.Infrastructure.Persistence;

namespace API.UnitTests.Database;

/// <summary>
/// Builds every registered module <see cref="DbContext"/> model across supported providers and asserts
/// zero fixable EF Core model-building warnings (such as missing <c>HasSentinel</c> values or
/// empty <c>IEntityTypeConfiguration</c> assembly scans like <c>SportsCore.Infrastructure</c>).
/// </summary>
public sealed class EfCoreModelStartupWarningTests
{
    private static readonly string[] IgnoredIntentionalSecurityEventSubstrings =
    [
        "SensitiveDataLoggingEnabledWarning",
        "Sensitive data logging is enabled",
    ];

    [Theory]
    [InlineData(
        "PostgreSql",
        "Host=localhost;Port=5432;Database=SCRIPE_TEST;Username=scripe_app;Password=test;"
    )]
    [InlineData(
        "SqlServer",
        "Server=localhost;Database=SCRIPE_TEST;User Id=sa;Password=TestPassword123!;TrustServerCertificate=true;"
    )]
    [InlineData(
        "Oracle",
        "Data Source=localhost:1521/FREEPDB1;User Id=scripe;Password=TestPassword123!;"
    )]
    public void AllModuleDbContexts_BuildModelsWithoutFixableEfCoreWarnings(
        string providerName,
        string connectionString
    )
    {
        var previousModule = Environment.GetEnvironmentVariable("MODULE_NAME");
        var recorder = new WarningRecordingLoggerProvider();

        try
        {
            Environment.SetEnvironmentVariable("MODULE_NAME", null);

            var builder = WebApplication.CreateBuilder(
                new WebApplicationOptions
                {
                    EnvironmentName = "Development",
                    ApplicationName = typeof(SwaggerExtensions).Assembly.GetName().Name,
                    Args = [],
                }
            );
            builder.Configuration.Sources.Clear();
            builder.Configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Database:Mode"] = "Single",
                    ["Database:Provider"] = providerName,
                    ["Database:ConnectionString"] = connectionString,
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
            builder.RegisterAdditionalServices();

            // Bypass Serilog / OTel host log filtering so EF Core diagnostics reach recorder directly.
            for (var i = builder.Services.Count - 1; i >= 0; i--)
            {
                if (
                    builder.Services[i].ServiceType == typeof(ILoggerFactory)
                    || builder.Services[i].ServiceType == typeof(ILoggerProvider)
                )
                {
                    builder.Services.RemoveAt(i);
                }
            }
            builder.Services.AddLogging(logging =>
            {
                logging.ClearProviders();
                logging.SetMinimumLevel(LogLevel.Debug);
                logging.AddProvider(recorder);
            });

            using var sp = builder.Services.BuildServiceProvider();
            using var scope = sp.CreateScope();

            var dbContextTypes = builder
                .Services.Select(d => d.ServiceType)
                .Where(t => typeof(DbContext).IsAssignableFrom(t) && !t.IsAbstract)
                .Distinct()
                .OrderBy(t => t.FullName, StringComparer.Ordinal)
                .ToList();

            dbContextTypes.Count.Should().BeGreaterThanOrEqualTo(20);

            foreach (var dbContextType in dbContextTypes)
            {
                var db = (DbContext)scope.ServiceProvider.GetRequiredService(dbContextType);
                _ = ((IInfrastructure<IServiceProvider>)db).Instance;
                _ = db.Model;
            }

            var sportsCoreConfigCount = typeof(SportsCoreDbContext)
                .Assembly.GetTypes()
                .Count(t =>
                    t.IsClass
                    && !t.IsAbstract
                    && t.GetInterfaces()
                        .Any(i =>
                            i.IsGenericType
                            && i.GetGenericTypeDefinition() == typeof(IEntityTypeConfiguration<>)
                        )
                );
            sportsCoreConfigCount.Should().BeGreaterThanOrEqualTo(5);

            recorder
                .Warnings.Any(w =>
                    w.Category.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
                )
                .Should()
                .BeTrue(
                    "EF Core diagnostics logger must be active during DbContext model creation"
                );

            var efWarnings = recorder
                .Warnings.Where(w =>
                    (
                        w.LogLevel >= LogLevel.Warning
                        || w.Message.Contains(
                            "IEntityTypeConfiguration",
                            StringComparison.OrdinalIgnoreCase
                        )
                        || w.Message.Contains("HasSentinel", StringComparison.OrdinalIgnoreCase)
                        || w.Message.Contains("sentinel", StringComparison.OrdinalIgnoreCase)
                    )
                    && w.Category.StartsWith(
                        "Microsoft.EntityFrameworkCore",
                        StringComparison.Ordinal
                    )
                    && !IgnoredIntentionalSecurityEventSubstrings.Any(s =>
                        w.Message.Contains(s, StringComparison.OrdinalIgnoreCase)
                        || w.EventName.Contains(s, StringComparison.OrdinalIgnoreCase)
                    )
                )
                .Select(w => $"[{w.LogLevel}:{w.EventName}] {w.Message}")
                .ToList();

            efWarnings
                .Should()
                .BeEmpty(
                    $"EF Core emitted unexpected model/startup warnings on provider '{providerName}': "
                        + string.Join(Environment.NewLine, efWarnings)
                );
        }
        finally
        {
            Environment.SetEnvironmentVariable("MODULE_NAME", previousModule);
        }
    }

    private sealed record RecordedWarning(
        LogLevel LogLevel,
        string Category,
        string EventName,
        string Message
    );

    private sealed class WarningRecordingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<RecordedWarning> Warnings { get; } = new();

        public ILogger CreateLogger(string categoryName) =>
            new WarningRecordingLogger(categoryName, Warnings);

        public void Dispose() { }
    }

    private sealed class WarningRecordingLogger(
        string category,
        ConcurrentQueue<RecordedWarning> warnings
    ) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Debug;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            if (logLevel < LogLevel.Debug)
            {
                return;
            }

            if (
                logLevel < LogLevel.Warning
                && !category.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
            )
            {
                return;
            }

            warnings.Enqueue(
                new RecordedWarning(
                    logLevel,
                    category,
                    eventId.Name ?? eventId.Id.ToString(),
                    formatter(state, exception)
                )
            );
        }
    }
}
