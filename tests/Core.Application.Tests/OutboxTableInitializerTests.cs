using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Application.Tests;

public sealed class OutboxTableInitializerTests
{
    [Fact]
    public void Default_context_excludes_outbox_tables_from_ef_migrations()
    {
        using var context = CreateProbeContext(includeOutboxInMigrations: false);

        Assert.True(context.Model.FindEntityType(typeof(OutboxMessage))!.GetIsTableExcludedFromMigrations());
        Assert.True(context.Model.FindEntityType(typeof(InboxMessage))!.GetIsTableExcludedFromMigrations());
    }

    [Fact]
    public void Migration_owned_context_includes_outbox_tables_in_ef_migrations()
    {
        using var context = CreateProbeContext(includeOutboxInMigrations: true);

        Assert.False(context.Model.FindEntityType(typeof(OutboxMessage))!.GetIsTableExcludedFromMigrations());
        Assert.False(context.Model.FindEntityType(typeof(InboxMessage))!.GetIsTableExcludedFromMigrations());
    }

    [Fact]
    public void Identity_postgresql_context_excludes_outbox_tables_from_migrations()
    {
        var options = new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=identity-outbox-model-test;Timeout=1;Command Timeout=1")
            .Options;
        using var context = new PostgreSqlIdentityDbContext(
            options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" });

        Assert.True(context.Model.FindEntityType(typeof(OutboxMessage))!.GetIsTableExcludedFromMigrations());
        Assert.True(context.Model.FindEntityType(typeof(InboxMessage))!.GetIsTableExcludedFromMigrations());
    }

    [Fact]
    public void Identity_sqlserver_context_keeps_outbox_tables_migration_owned()
    {
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlServer("Server=localhost;Database=identity-outbox-model-test;Integrated Security=true")
            .Options;
        using var context = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Mode = "Single", Provider = "SqlServer" });

        Assert.False(context.Model.FindEntityType(typeof(OutboxMessage))!.GetIsTableExcludedFromMigrations());
        Assert.False(context.Model.FindEntityType(typeof(InboxMessage))!.GetIsTableExcludedFromMigrations());
    }

    [Fact]
    public void Identity_oracle_context_keeps_outbox_tables_migration_owned()
    {
        var options = new DbContextOptionsBuilder<OracleIdentityDbContext>()
            .UseOracle(
                "Data Source=localhost;User Id=dummy;Password=dummy",
                provider => provider.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion19))
            .Options;
        using var context = new OracleIdentityDbContext(
            options,
            new DatabaseOptions { Mode = "Single", Provider = "Oracle" });

        Assert.False(context.Model.FindEntityType(typeof(OutboxMessage))!.GetIsTableExcludedFromMigrations());
        Assert.False(context.Model.FindEntityType(typeof(InboxMessage))!.GetIsTableExcludedFromMigrations());
    }

    [Fact]
    public async Task Single_database_mode_skips_when_context_owns_outbox_migrations()
    {
        var log = new RecordingLogger<OutboxTableInitializer>();
        await RunInitializerAsync(
            new DatabaseOptions { Mode = "Single" },
            ownsOutboxMigrations: true,
            log);

        Assert.DoesNotContain(log.Levels, level => level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Multi_database_mode_skips_when_context_owns_outbox_migrations()
    {
        var log = new RecordingLogger<OutboxTableInitializer>();
        await RunInitializerAsync(
            new DatabaseOptions { Mode = "Multi" },
            ownsOutboxMigrations: true,
            log);

        Assert.DoesNotContain(log.Levels, level => level >= LogLevel.Warning);
    }

    private static async Task RunInitializerAsync(
        DatabaseOptions databaseOptions,
        bool ownsOutboxMigrations,
        RecordingLogger<OutboxTableInitializer> log)
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => new OutboxProbeDbContext(
            new DbContextOptionsBuilder<OutboxProbeDbContext>()
                .UseNpgsql("Host=127.0.0.1;Port=1;Database=outbox-guard-test;Timeout=1;Command Timeout=1")
                .Options,
            databaseOptions,
            ownsOutboxMigrations));

        await using var provider = services.BuildServiceProvider();
        var registry = new OutboxContextRegistry(
            [new OutboxContextRegistration(typeof(OutboxProbeDbContext))]);
        var initializer = new OutboxTableInitializer(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            log);

        await initializer.StartAsync(CancellationToken.None);
    }

    private static OutboxProbeDbContext CreateProbeContext(bool includeOutboxInMigrations)
    {
        var options = new DbContextOptionsBuilder<OutboxProbeDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=outbox-model-test;Timeout=1;Command Timeout=1")
            .Options;

        return new OutboxProbeDbContext(
            options,
            new DatabaseOptions { Mode = "Single" },
            includeOutboxInMigrations);
    }

    private sealed class OutboxProbeDbContext(
        DbContextOptions<OutboxProbeDbContext> options,
        DatabaseOptions databaseOptions,
        bool ownsOutboxMigrations)
        : BaseDbContext(options, databaseOptions)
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
            Func<TState, Exception?, string> formatter) => Levels.Add(logLevel);
    }
}
