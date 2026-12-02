using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Core.Application.Tests.Outbox;

/// <summary>
/// Regression tests verifying <see cref="OutboxTableInitializer"/> skips relational contexts whose EF Core
/// migrations already include <see cref="OutboxMessage"/> (even when <c>IncludeOutboxInMigrations</c> was left
/// <see langword="false"/>), preventing initial-migration <c>42P07 relation already exists</c> collisions.
/// </summary>
public sealed class OutboxTableInitializerMigrationGuardTests
{
    [Fact]
    public async Task Initializer_SkipsContextWithMigrationsContainingOutbox_EvenWhenIncludeOutboxIsFalse()
    {
        var log = new RecordingLogger<OutboxTableInitializer>();
        var services = new ServiceCollection();
        services.AddScoped(_ => new MigrationBackedOutboxProbeDbContext(
            new DbContextOptionsBuilder<MigrationBackedOutboxProbeDbContext>()
                .UseNpgsql(
                    "Host=127.0.0.1;Port=1;Database=outbox-migration-guard;Timeout=1;Command Timeout=1",
                    npgsql =>
                        npgsql.MigrationsAssembly(
                            typeof(OutboxTableInitializerMigrationGuardTests)
                                .Assembly.GetName()
                                .Name
                        )
                )
                .Options,
            new DatabaseOptions { Mode = "Single" }
        ));

        await using var provider = services.BuildServiceProvider();
        var registry = new OutboxContextRegistry([
            new OutboxContextRegistration(typeof(MigrationBackedOutboxProbeDbContext)),
        ]);
        var initializer = new OutboxTableInitializer(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            log
        );

        await initializer.StartAsync(CancellationToken.None);

        Assert.True(
            log.Entries.All(e => e.Level < LogLevel.Warning),
            $"Unexpected warning/error log(s): {string.Join(" | ", log.Entries.Where(e => e.Level >= LogLevel.Warning).Select(e => $"{e.Level}: {e.Message}"))}"
        );
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) =>
            Entries.Add(
                (
                    logLevel,
                    $"{formatter(state, exception)} ({exception?.GetType().Name}: {exception?.Message})"
                )
            );
    }
}

internal sealed class MigrationBackedOutboxProbeDbContext(
    DbContextOptions<MigrationBackedOutboxProbeDbContext> options,
    DatabaseOptions databaseOptions
) : BaseDbContext(options, databaseOptions)
{
    protected override bool IncludeOutboxInMigrations => false;
}

[DbContext(typeof(MigrationBackedOutboxProbeDbContext))]
[Migration("20261129000000_OutboxProbeInitial")]
internal sealed class MigrationBackedOutboxProbeInitialMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) { }
}
