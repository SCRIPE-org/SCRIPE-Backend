using System.Net;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Entities;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;
using Venue.Domain.Entities;
using Venue.Infrastructure.Persistence;

namespace API.IntegrationTests.Persistence;

[Collection("DatabaseCollection")]
public sealed class CommittedEntityAuditPostgreSqlTests : BaseIntegrationTest
{
    public CommittedEntityAuditPostgreSqlTests(TestWebApplicationFactory factory) : base(factory) { }

    [ApiPostgreSqlScratchFact]
    public async Task Outbox_processor_delivers_redelivered_committed_audit_once()
    {
        var occurredOn = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var auditLog = new AuditLog
        {
            Id = Guid.NewGuid(),
            EventType = "Create",
            EntityType = "OrganizationCore.Branch",
            EntityId = Guid.NewGuid().ToString("D"),
            TenantId = Guid.NewGuid(),
            Timestamp = occurredOn,
            IsSuccess = true,
            NewValues = "{\"name\":\"Synthetic PostgreSQL audit acceptance\"}",
        };
        var committedEvent = new EntityChangeAuditCommittedEvent(
            auditLog.Id,
            auditLog.Timestamp,
            auditLog);
        var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var serialized = JsonSerializer.Serialize(committedEvent, jsonOptions);
        var deserialized = Assert.IsType<EntityChangeAuditCommittedEvent>(
            JsonSerializer.Deserialize(serialized, typeof(EntityChangeAuditCommittedEvent), jsonOptions));

        var messageIds = new[] { Guid.NewGuid(), Guid.NewGuid() };
        await using (var seedScope = Factory.Services.CreateAsyncScope())
        {
            var context = seedScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            context.OutboxMessages.AddRange(messageIds.Select(messageId => new OutboxMessage
            {
                Id = messageId,
                Type = typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName!,
                Content = serialized,
                OccurredOn = occurredOn,
            }));
            await context.SaveChangesAsync();
        }

        var registry = new OutboxContextRegistry(
            [new OutboxContextRegistration(typeof(PostgreSqlIdentityDbContext))]);
        var processorLogger = new OutboxProcessorFailureLogger();

        await using (var processorScope = Factory.Services.CreateAsyncScope())
        {
            var processor = new OutboxProcessorJob(
                Factory.Services.GetRequiredService<IServiceScopeFactory>(),
                registry,
                Factory.Services.GetRequiredService<IDistributedLock>(),
                processorLogger);
            await processor.ExecuteAsync();
        }
        Assert.Empty(processorLogger.Failures);

        await using var verificationScope = Factory.Services.CreateAsyncScope();
        var verificationContext = verificationScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var persisted = await verificationContext.AuditLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(log => log.Id == auditLog.Id && log.TenantId == auditLog.TenantId)
            .ToListAsync();
        var processedMessages = await verificationContext.OutboxMessages.AsNoTracking()
            .Where(message => messageIds.Contains(message.Id))
            .ToListAsync();

        Assert.Equal(messageIds.Length, processedMessages.Count);
        Assert.All(processedMessages, message => Assert.True(
            message.ProcessedOn is not null,
            $"Outbox delivery failed: retry count {message.RetryCount}; error type {GetErrorType(message.Error)}."));
        Assert.All(processedMessages, message => Assert.Equal(0, message.RetryCount));
        Assert.Single(persisted);
        Assert.Equal(auditLog.EntityId, persisted[0].EntityId);
        Assert.Equal(auditLog.EventType, persisted[0].EventType);
    }

    [ApiPostgreSqlScratchFact]
    public async Task Venue_change_flows_through_its_postgresql_outbox_to_central_audit_and_redelivers_once()
    {
        var venueConnectionString = RequireVenueScratchConnection();
        await VerifyCommittedAuditOutboxRedeliveryAsync(
            venueConnectionString,
            typeof(PostgreSqlVenueDbContext),
            (tenantId, actorId, interceptors) =>
                CreateVenueContext(venueConnectionString, tenantId, actorId, interceptors));
    }

    [ApiPostgreSqlScratchFact]
    public async Task Venue_change_flows_through_its_sqlserver_outbox_to_central_audit_and_redelivers_once()
    {
        var venueConnectionString = RequireVenueSqlServerScratchConnection();
        await VerifyCommittedAuditOutboxRedeliveryAsync(
            venueConnectionString,
            typeof(SqlServerVenueDbContext),
            (tenantId, actorId, interceptors) =>
                CreateSqlServerVenueContext(venueConnectionString, tenantId, actorId, interceptors));
    }

    private async Task VerifyCommittedAuditOutboxRedeliveryAsync<TContext>(
        string venueConnectionString,
        Type contextType,
        Func<Guid, Guid, IInterceptor[], TContext> createVenueContext)
        where TContext : BaseDbContext
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FacilityResourceProfileId = Guid.NewGuid(),
            Name = $"Synthetic Venue audit delivery {Guid.NewGuid():N}",
        };

        await using (var migrationContext = createVenueContext(tenantId, actorId, []))
        {
            if (migrationContext.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true)
            {
                await migrationContext.EnsureSchemaCreatedAsync();
            }

            await migrationContext.Database.MigrateAsync();
        }

        await EnsureOutboxTablesAsync(contextType, createVenueContext, tenantId, actorId);

        await using (var schemaContext = createVenueContext(tenantId, actorId, []))
        {
            var providerName = schemaContext.Database.ProviderName ?? string.Empty;
            if (providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
                await AssertPostgreSqlOutboxTimestampColumnsAsync(schemaContext);
            else if (providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
                await AssertSqlServerOutboxTableShapeAsync(schemaContext);
        }

        var auditInterceptor = new AuditableEntityInterceptor(
            Factory.Services.GetRequiredService<IServiceScopeFactory>());
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var auditEventId = Guid.Empty;
        var sensitiveSentinel = $"outbox-sensitive-{Guid.NewGuid():N}";
        var processorLogger = new OutboxProcessorFailureLogger();
        try
        {
            await using (var venueContext = createVenueContext(tenantId, actorId, [auditInterceptor, transactionInterceptor]))
            {
                venueContext.Set<SchedulableResource>().Add(resource);
                await venueContext.SaveChangesAsync();
                var message = await venueContext.OutboxMessages.AsNoTracking()
                    .Where(row => row.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName &&
                                  row.Content.Contains(resource.Id.ToString()))
                    .SingleAsync();
                var committedEvent = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                    message.Content,
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
                Assert.NotNull(committedEvent);
                auditEventId = committedEvent.EventId;
            }

            await using var apiPublisherScope = Factory.Services.CreateAsyncScope();
            var apiPublisher = apiPublisherScope.ServiceProvider.GetRequiredService<IDomainEventPublisher>();
            var failOnceAfterCommitPublisher = new FailOnceAfterCommitDomainEventPublisher(apiPublisher, sensitiveSentinel);
            var processorServices = new ServiceCollection();
            processorServices.AddSingleton<IDistributedLock>(
                new Core.Infrastructure.Locking.InMemoryDistributedLock(
                    NullLogger<Core.Infrastructure.Locking.InMemoryDistributedLock>.Instance));
            processorServices.AddScoped(
                contextType,
                _ => createVenueContext(tenantId, actorId, [auditInterceptor, transactionInterceptor]));
            processorServices.AddScoped<IDomainEventPublisher>(_ => failOnceAfterCommitPublisher);
            await using var processorProvider = processorServices.BuildServiceProvider();
            var registry = new OutboxContextRegistry(
                [new OutboxContextRegistration(contextType)]);
            var processor = new OutboxProcessorJob(
                processorProvider.GetRequiredService<IServiceScopeFactory>(),
                registry,
                processorProvider.GetRequiredService<IDistributedLock>(),
                processorLogger);

            await processor.ExecuteAsync();

            await using (var verification = createVenueContext(tenantId, actorId, []))
            {
                var message = await verification.OutboxMessages.AsNoTracking()
                    .SingleAsync(row => row.Id == auditEventId);
                Assert.Null(message.ProcessedOn);
                Assert.Equal(1, message.RetryCount);
                Assert.Equal("TimeoutException", message.Error);
                Assert.DoesNotContain(sensitiveSentinel, message.Error, StringComparison.Ordinal);
            }

            Assert.DoesNotContain(processorLogger.Entries,
                entry => entry.Contains(sensitiveSentinel, StringComparison.Ordinal));
            Assert.All(processorLogger.Exceptions, exception => Assert.Null(exception));

            await using (var centralScope = Factory.Services.CreateAsyncScope())
            {
                var central = centralScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
                var audit = await central.AuditLogs.IgnoreQueryFilters().AsNoTracking()
                    .SingleAsync(row => row.Id == auditEventId && row.EntityId == resource.Id.ToString());
                Assert.Equal(nameof(SchedulableResource), audit.EntityType);
                Assert.Equal(AuditEventTypes.Create, audit.EventType);
            }

            await processor.ExecuteAsync();

            await using (var verification = createVenueContext(tenantId, actorId, []))
            {
                var message = await verification.OutboxMessages.AsNoTracking()
                    .SingleAsync(row => row.Id == auditEventId);
                Assert.NotNull(message.ProcessedOn);
                Assert.Equal(1, message.RetryCount);
                Assert.Null(message.Error);
            }

            await using (var centralScope = Factory.Services.CreateAsyncScope())
            {
                var central = centralScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
                Assert.Equal(1, await central.AuditLogs.IgnoreQueryFilters().AsNoTracking()
                    .CountAsync(row => row.Id == auditEventId && row.EntityId == resource.Id.ToString()));
            }
        }
        finally
        {
            await using var venueCleanup = createVenueContext(tenantId, actorId, []);
            await venueCleanup.Set<SchedulableResource>().IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resource.Id)
                .ExecuteDeleteAsync();
            await venueCleanup.OutboxMessages
                .Where(row => row.Content.Contains(resource.Id.ToString()))
                .ExecuteDeleteAsync();

            await using var apiCleanup = Factory.Services.CreateAsyncScope();
            var central = apiCleanup.ServiceProvider.GetRequiredService<IdentityDbContext>();
            if (auditEventId != Guid.Empty)
            {
                await central.AuditLogs.IgnoreQueryFilters()
                    .Where(row => row.Id == auditEventId)
                    .ExecuteDeleteAsync();
            }
        }
    }

    private static async Task EnsureOutboxTablesAsync<TContext>(
        Type contextType,
        Func<Guid, Guid, IInterceptor[], TContext> createVenueContext,
        Guid tenantId,
        Guid actorId)
        where TContext : BaseDbContext
    {
        var services = new ServiceCollection();
        services.AddScoped(contextType, _ => createVenueContext(tenantId, actorId, []));
        await using var provider = services.BuildServiceProvider();
        var initializer = new OutboxTableInitializer(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new OutboxContextRegistry([new OutboxContextRegistration(contextType)]),
            NullLogger<OutboxTableInitializer>.Instance);

        await initializer.StartAsync(CancellationToken.None);
    }

    private static async Task AssertPostgreSqlOutboxTimestampColumnsAsync(DbContext context)
    {
        var schema = context.Model.FindEntityType(typeof(OutboxMessage))?.GetSchema() ?? "public";
        await context.Database.OpenConnectionAsync();
        try
        {
            await using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = """
                SELECT table_name, column_name, data_type
                FROM information_schema.columns
                WHERE table_schema = @schema
                  AND ((table_name = 'outbox_messages' AND column_name IN ('occurred_on', 'processed_on'))
                    OR (table_name = 'inbox_messages' AND column_name = 'processed_on'))
                """;
            command.Parameters.Add(new NpgsqlParameter("schema", schema));

            var actualTypes = new Dictionary<string, string>(StringComparer.Ordinal);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var key = $"{reader.GetString(0)}.{reader.GetString(1)}";
                actualTypes.Add(key, reader.GetString(2));
            }

            Assert.Equal(3, actualTypes.Count);
            Assert.All(actualTypes.Values, type => Assert.Equal("timestamp with time zone", type));
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private static async Task AssertSqlServerOutboxTableShapeAsync(DbContext context)
    {
        var schema = context.Model.FindEntityType(typeof(OutboxMessage))?.GetSchema() ?? "dbo";
        await context.Database.OpenConnectionAsync();
        try
        {
            await using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = """
                SELECT t.name, c.name, ty.name
                FROM sys.tables AS t
                JOIN sys.schemas AS s ON s.schema_id = t.schema_id
                JOIN sys.columns AS c ON c.object_id = t.object_id
                JOIN sys.types AS ty ON ty.user_type_id = c.user_type_id
                WHERE s.name = @schema
                  AND ((t.name = 'OutboxMessages' AND c.name IN
                        ('Id', 'Type', 'Content', 'OccurredOn', 'ProcessedOn', 'RetryCount', 'Error'))
                    OR (t.name = 'InboxMessages' AND c.name IN
                        ('EventId', 'HandlerName', 'ProcessedOn')))
                """;
            command.Parameters.Add(new SqlParameter("@schema", schema));

            var actualTypes = new Dictionary<string, string>(StringComparer.Ordinal);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                actualTypes.Add($"{reader.GetString(0)}.{reader.GetString(1)}", reader.GetString(2));

            Assert.Equal(10, actualTypes.Count);
            Assert.Equal("datetime2", actualTypes["OutboxMessages.OccurredOn"]);
            Assert.Equal("datetime2", actualTypes["OutboxMessages.ProcessedOn"]);
            Assert.Equal("datetime2", actualTypes["InboxMessages.ProcessedOn"]);
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private static PostgreSqlVenueDbContext CreateVenueContext(
        string connectionString,
        Guid tenantId,
        Guid actorId,
        params IInterceptor[] interceptors)
    {
        var venueConnectionString = new NpgsqlConnectionStringBuilder(connectionString)
        {
            SearchPath = "venue,public",
        }.ConnectionString;
        var options = new DbContextOptionsBuilder<PostgreSqlVenueDbContext>()
            .UseNpgsql(venueConnectionString, provider =>
                provider.MigrationsAssembly(typeof(PostgreSqlVenueDbContext).Assembly.GetName().Name));
        if (interceptors.Length > 0)
        {
            options.AddInterceptors(interceptors);
        }

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        return new PostgreSqlVenueDbContext(options.Options, new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = venueConnectionString,
            EnableRetryOnFailure = false,
        }, currentUser);
    }

    private static SqlServerVenueDbContext CreateSqlServerVenueContext(
        string connectionString,
        Guid tenantId,
        Guid actorId,
        params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<SqlServerVenueDbContext>()
            .UseSqlServer(connectionString, provider =>
                provider.MigrationsAssembly(typeof(SqlServerVenueDbContext).Assembly.GetName().Name));
        if (interceptors.Length > 0)
        {
            options.AddInterceptors(interceptors);
        }

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        return new SqlServerVenueDbContext(options.Options, new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "SqlServer",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        }, currentUser);
    }

    private static string RequireVenueScratchConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable("SCRIPE_VENUE_POSTGRESQL_TEST");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set SCRIPE_VENUE_POSTGRESQL_TEST to the approved disposable Venue PostgreSQL database.");
        }

        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback = string.Equals(parsed.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                         (IPAddress.TryParse(parsed.Host, out var address) && IPAddress.IsLoopback(address));
        if (!isLoopback || !string.Equals(parsed.Database, "SCRIPE_SHARED_SF_VENUE_TEST", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Venue audit delivery acceptance requires the exact approved loopback scratch database.");
        }

        return connectionString;
    }

    private static string RequireVenueSqlServerScratchConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable("SCRIPE_VENUE_SQLSERVER_TEST");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set SCRIPE_VENUE_SQLSERVER_TEST to the approved disposable Venue SQL Server LocalDB database.");
        }

        var parsed = new SqlConnectionStringBuilder(connectionString);
        if (!parsed.DataSource.Contains("(localdb)\\MSSQLLocalDB", StringComparison.OrdinalIgnoreCase) ||
            !parsed.IntegratedSecurity ||
            !string.Equals(parsed.InitialCatalog, "SCRIPE_SHARED_SF_VENUE_SQLSERVER_TEST", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Venue audit delivery acceptance requires the exact approved SQL Server LocalDB scratch database.");
        }

        return connectionString;
    }

    private static string GetErrorType(string? error) =>
        string.IsNullOrWhiteSpace(error) ? "none" : error.Split(':', 2)[0];
}

internal sealed class OutboxProcessorFailureLogger : ILogger<OutboxProcessorJob>
{
    public List<string> Failures { get; } = [];
    public List<string> Entries { get; } = [];
    public List<Exception?> Exceptions { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        Entries.Add(formatter(state, exception));
        Exceptions.Add(exception);
        if (logLevel >= LogLevel.Warning)
        {
            Failures.Add(Entries[^1]);
        }
    }
}

public sealed class ApiPostgreSqlScratchFactAttribute : FactAttribute
{
    public ApiPostgreSqlScratchFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(TestWebApplicationFactory.ConnectionVariable)))
        {
            Skip = "Requires the explicitly configured disposable API PostgreSQL scratch database.";
        }
    }
}

/// <summary>Simulates a lost publish acknowledgment after the receiver's database commit.</summary>
internal sealed class FailOnceAfterCommitDomainEventPublisher(
    IDomainEventPublisher inner,
    string sensitiveSentinel)
    : IDomainEventPublisher
{
    private int _shouldFail = 1;

    public async Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default)
        where TEvent : IDomainEvent
    {
        await inner.PublishAsync(domainEvent, ct);
        if (Interlocked.Exchange(ref _shouldFail, 0) == 1)
        {
            throw new TimeoutException($"Synthetic acknowledgment loss {sensitiveSentinel} after central audit commit.");
        }
    }

    public Task PublishAllAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken ct = default) =>
        inner.PublishAllAsync(domainEvents, ct);
}

