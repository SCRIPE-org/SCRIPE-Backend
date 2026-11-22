using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OrganizationCore.Infrastructure.Persistence;

namespace OrganizationCore.Application.Tests.Infrastructure;

public sealed class OutboxMigrationOwnershipTests
{
    [Fact]
    public async Task All_provider_contexts_skip_core_initializer_when_module_migrations_own_queue_tables()
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => new SqlServerOrganizationCoreDbContext(
            new DbContextOptionsBuilder<SqlServerOrganizationCoreDbContext>().Options,
            new DatabaseOptions { Provider = nameof(DatabaseProvider.SqlServer) }
        ));
        services.AddScoped(_ => new OracleOrganizationCoreDbContext(
            new DbContextOptionsBuilder<OracleOrganizationCoreDbContext>().Options,
            new DatabaseOptions { Provider = nameof(DatabaseProvider.Oracle) }
        ));
        services.AddScoped(_ => new PostgreSqlOrganizationCoreDbContext(
            new DbContextOptionsBuilder<PostgreSqlOrganizationCoreDbContext>().Options,
            new DatabaseOptions { Provider = nameof(DatabaseProvider.PostgreSql) }
        ));

        await using var provider = services.BuildServiceProvider();
        var registry = new OutboxContextRegistry([
            new OutboxContextRegistration(typeof(SqlServerOrganizationCoreDbContext)),
            new OutboxContextRegistration(typeof(OracleOrganizationCoreDbContext)),
            new OutboxContextRegistration(typeof(PostgreSqlOrganizationCoreDbContext)),
        ]);
        var logger = new RecordingLogger();
        var initializer = new OutboxTableInitializer(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            logger
        );

        await initializer.StartAsync(CancellationToken.None);

        Assert.Equal(
            3,
            logger.Entries.Count(entry =>
                entry.Level == LogLevel.Debug
                && entry.Message.Contains("schema is migration-owned", StringComparison.Ordinal)
            )
        );
        Assert.DoesNotContain(logger.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    private sealed class RecordingLogger : ILogger<OutboxTableInitializer>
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
        )
        {
            Entries.Add((logLevel, formatter(state, exception)));
        }
    }
}
