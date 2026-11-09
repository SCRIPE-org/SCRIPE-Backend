using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Application.Tests;

public sealed class OutboxTableInitializerTests
{
    [Fact]
    public async Task Single_database_mode_skips_the_context_that_owns_outbox_migrations()
    {
        var log = new RecordingLogger<OutboxTableInitializer>();
        await RunInitializerAsync(
            new DatabaseOptions { Mode = "Single" },
            ownsOutboxMigrations: true,
            log
        );

        Assert.DoesNotContain(log.Levels, level => level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Multi_database_mode_skips_the_context_that_owns_outbox_migrations()
    {
        var log = new RecordingLogger<OutboxTableInitializer>();
        await RunInitializerAsync(
            new DatabaseOptions { Mode = "Multi" },
            ownsOutboxMigrations: true,
            log
        );

        Assert.DoesNotContain(log.Levels, level => level >= LogLevel.Warning);
    }

    private static async Task RunInitializerAsync(
        DatabaseOptions databaseOptions,
        bool ownsOutboxMigrations,
        RecordingLogger<OutboxTableInitializer> log
    )
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => new OutboxProbeDbContext(
            new DbContextOptionsBuilder<OutboxProbeDbContext>()
                .UseNpgsql(
                    "Host=127.0.0.1;Port=1;Database=outbox-guard-test;Timeout=1;Command Timeout=1"
                )
                .Options,
            databaseOptions,
            ownsOutboxMigrations
        ));

        await using var provider = services.BuildServiceProvider();
        var registry = new OutboxContextRegistry([
            new OutboxContextRegistration(typeof(OutboxProbeDbContext)),
        ]);
        var initializer = new OutboxTableInitializer(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            log
        );

        await initializer.StartAsync(CancellationToken.None);
    }

    private sealed class OutboxProbeDbContext(
        DbContextOptions<OutboxProbeDbContext> options,
        DatabaseOptions databaseOptions,
        bool ownsOutboxMigrations
    ) : BaseDbContext(options, databaseOptions)
    {
        protected override bool IncludeOutboxInMigrations => ownsOutboxMigrations;
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Levels.Add(logLevel);
    }
}
