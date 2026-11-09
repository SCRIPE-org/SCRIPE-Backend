using System.Data.Common;
using System.Net;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Entities;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Core.Infrastructure.Hubs;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.Services;
using Identity.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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
    public CommittedEntityAuditPostgreSqlTests(TestWebApplicationFactory factory)
        : base(factory) { }

    [ApiPostgreSqlScratchFact]
    public async Task Outbox_processor_dead_letters_null_payload_instead_of_acknowledging_it()
    {
        var messageId = Guid.NewGuid();
        await using (var seedScope = Factory.Services.CreateAsyncScope())
        {
            var context = seedScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            context.OutboxMessages.Add(
                new OutboxMessage
                {
                    Id = messageId,
                    Type = typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName!,
                    Content = "null",
                    OccurredOn = DateTime.UtcNow,
                }
            );
            await context.SaveChangesAsync();
        }

        var registry = new OutboxContextRegistry([
            new OutboxContextRegistration(typeof(PostgreSqlIdentityDbContext)),
        ]);
        await using (var processorScope = Factory.Services.CreateAsyncScope())
        {
            var processor = new OutboxProcessorJob(
                Factory.Services.GetRequiredService<IServiceScopeFactory>(),
                registry,
                Factory.Services.GetRequiredService<IDistributedLock>(),
                NullLogger<OutboxProcessorJob>.Instance
            );
            await processor.ExecuteAsync();
        }

        await using var verificationScope = Factory.Services.CreateAsyncScope();
        var verificationContext =
            verificationScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var message = await verificationContext
            .OutboxMessages.AsNoTracking()
            .SingleAsync(outboxMessage => outboxMessage.Id == messageId);

        Assert.Null(message.ProcessedOn);
        Assert.Equal(5, message.RetryCount);
        Assert.Equal("NullOutboxPayload", message.Error);
    }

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
            auditLog
        );
        var jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };
        var serialized = JsonSerializer.Serialize(committedEvent, jsonOptions);
        var deserialized = Assert.IsType<EntityChangeAuditCommittedEvent>(
            JsonSerializer.Deserialize(
                serialized,
                typeof(EntityChangeAuditCommittedEvent),
                jsonOptions
            )
        );

        var messageIds = new[] { Guid.NewGuid(), Guid.NewGuid() };
        await using (var seedScope = Factory.Services.CreateAsyncScope())
        {
            var context = seedScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            context.OutboxMessages.AddRange(
                messageIds.Select(messageId => new OutboxMessage
                {
                    Id = messageId,
                    Type = typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName!,
                    Content = serialized,
                    OccurredOn = occurredOn,
                })
            );
            await context.SaveChangesAsync();
        }

        var registry = new OutboxContextRegistry([
            new OutboxContextRegistration(typeof(PostgreSqlIdentityDbContext)),
        ]);
        var processorLogger = new OutboxProcessorFailureLogger();

        await using (var processorScope = Factory.Services.CreateAsyncScope())
        {
            var processor = new OutboxProcessorJob(
                Factory.Services.GetRequiredService<IServiceScopeFactory>(),
                registry,
                Factory.Services.GetRequiredService<IDistributedLock>(),
                processorLogger
            );
            await processor.ExecuteAsync();
        }
        Assert.Empty(processorLogger.Failures);

        await using var verificationScope = Factory.Services.CreateAsyncScope();
        var verificationContext =
            verificationScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var persisted = await verificationContext
            .AuditLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(log => log.Id == auditLog.Id && log.TenantId == auditLog.TenantId)
            .ToListAsync();
        var processedMessages = await verificationContext
            .OutboxMessages.AsNoTracking()
            .Where(message => messageIds.Contains(message.Id))
            .ToListAsync();

        Assert.Equal(messageIds.Length, processedMessages.Count);
        Assert.All(
            processedMessages,
            message =>
                Assert.True(
                    message.ProcessedOn is not null,
                    $"Outbox delivery failed: retry count {message.RetryCount}; error type {GetErrorType(message.Error)}."
                )
        );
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
                CreateVenueContext(venueConnectionString, tenantId, actorId, interceptors)
        );
    }

    [VenueSqlServerScratchFact]
    public async Task Venue_change_flows_through_its_sqlserver_outbox_to_central_audit_and_redelivers_once()
    {
        var venueConnectionString = RequireVenueSqlServerScratchConnection();
        await VerifyCommittedAuditOutboxRedeliveryAsync(
            venueConnectionString,
            typeof(SqlServerVenueDbContext),
            (tenantId, actorId, interceptors) =>
                CreateSqlServerVenueContext(venueConnectionString, tenantId, actorId, interceptors)
        );
    }

    private async Task VerifyCommittedAuditOutboxRedeliveryAsync<TContext>(
        string venueConnectionString,
        Type contextType,
        Func<Guid, Guid, IInterceptor[], TContext> createVenueContext
    )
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
            if (
                migrationContext.Database.ProviderName?.Contains(
                    "Npgsql",
                    StringComparison.OrdinalIgnoreCase
                ) == true
            )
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
            Factory.Services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var auditEventId = Guid.Empty;
        var sensitiveSentinel = $"outbox-sensitive-{Guid.NewGuid():N}";
        var processorLogger = new OutboxProcessorFailureLogger();
        try
        {
            await using (
                var venueContext = createVenueContext(
                    tenantId,
                    actorId,
                    [auditInterceptor, transactionInterceptor]
                )
            )
            {
                venueContext.Set<SchedulableResource>().Add(resource);
                await venueContext.SaveChangesAsync();
                var message = await venueContext
                    .OutboxMessages.AsNoTracking()
                    .Where(row =>
                        row.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                        && row.Content.Contains(resource.Id.ToString())
                    )
                    .SingleAsync();
                var committedEvent = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                    message.Content,
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }
                );
                Assert.NotNull(committedEvent);
                auditEventId = committedEvent.EventId;
            }

            await using var apiPublisherScope = Factory.Services.CreateAsyncScope();
            var apiPublisher =
                apiPublisherScope.ServiceProvider.GetRequiredService<IDomainEventPublisher>();
            var failOnceAfterCommitPublisher = new FailOnceAfterCommitDomainEventPublisher(
                apiPublisher,
                auditEventId,
                sensitiveSentinel
            );
            var processorServices = new ServiceCollection();
            processorServices.AddSingleton<IDistributedLock>(
                new Core.Infrastructure.Locking.InMemoryDistributedLock(
                    NullLogger<Core.Infrastructure.Locking.InMemoryDistributedLock>.Instance
                )
            );
            processorServices.AddScoped(
                contextType,
                _ =>
                    createVenueContext(
                        tenantId,
                        actorId,
                        [auditInterceptor, transactionInterceptor]
                    )
            );
            processorServices.AddScoped<IDomainEventPublisher>(_ => failOnceAfterCommitPublisher);
            await using var processorProvider = processorServices.BuildServiceProvider();
            var registry = new OutboxContextRegistry([new OutboxContextRegistration(contextType)]);
            var processor = new OutboxProcessorJob(
                processorProvider.GetRequiredService<IServiceScopeFactory>(),
                registry,
                processorProvider.GetRequiredService<IDistributedLock>(),
                processorLogger
            );

            await processor.ExecuteAsync();

            await using (var verification = createVenueContext(tenantId, actorId, []))
            {
                var message = await verification
                    .OutboxMessages.AsNoTracking()
                    .SingleAsync(row => row.Id == auditEventId);
                Assert.Null(message.ProcessedOn);
                Assert.Equal(1, message.RetryCount);
                Assert.Equal("TimeoutException", message.Error);
                Assert.DoesNotContain(sensitiveSentinel, message.Error, StringComparison.Ordinal);
            }

            Assert.DoesNotContain(
                processorLogger.Entries,
                entry => entry.Contains(sensitiveSentinel, StringComparison.Ordinal)
            );
            Assert.All(processorLogger.Exceptions, exception => Assert.Null(exception));

            await using (var centralScope = Factory.Services.CreateAsyncScope())
            {
                var central = centralScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
                var audit = await central
                    .AuditLogs.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleAsync(row =>
                        row.Id == auditEventId && row.EntityId == resource.Id.ToString()
                    );
                Assert.Equal(nameof(SchedulableResource), audit.EntityType);
                Assert.Equal(AuditEventTypes.Create, audit.EventType);
            }

            await processor.ExecuteAsync();

            await using (var verification = createVenueContext(tenantId, actorId, []))
            {
                var message = await verification
                    .OutboxMessages.AsNoTracking()
                    .SingleAsync(row => row.Id == auditEventId);
                Assert.NotNull(message.ProcessedOn);
                Assert.Equal(1, message.RetryCount);
                Assert.Null(message.Error);
            }

            await using (var centralScope = Factory.Services.CreateAsyncScope())
            {
                var central = centralScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
                Assert.Equal(
                    1,
                    await central
                        .AuditLogs.IgnoreQueryFilters()
                        .AsNoTracking()
                        .CountAsync(row =>
                            row.Id == auditEventId && row.EntityId == resource.Id.ToString()
                        )
                );
            }
        }
        finally
        {
            await using var venueCleanup = createVenueContext(tenantId, actorId, []);
            await venueCleanup
                .Set<SchedulableResource>()
                .IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resource.Id)
                .ExecuteDeleteAsync();
            await venueCleanup
                .OutboxMessages.Where(row => row.Content.Contains(resource.Id.ToString()))
                .ExecuteDeleteAsync();

            await using var apiCleanup = Factory.Services.CreateAsyncScope();
            var central = apiCleanup.ServiceProvider.GetRequiredService<IdentityDbContext>();
            if (auditEventId != Guid.Empty)
            {
                await central
                    .AuditLogs.IgnoreQueryFilters()
                    .Where(row => row.Id == auditEventId)
                    .ExecuteDeleteAsync();
            }
        }
    }

    private static async Task EnsureOutboxTablesAsync<TContext>(
        Type contextType,
        Func<Guid, Guid, IInterceptor[], TContext> createVenueContext,
        Guid tenantId,
        Guid actorId
    )
        where TContext : BaseDbContext
    {
        var services = new ServiceCollection();
        services.AddScoped(contextType, _ => createVenueContext(tenantId, actorId, []));
        await using var provider = services.BuildServiceProvider();
        var initializer = new OutboxTableInitializer(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new OutboxContextRegistry([new OutboxContextRegistration(contextType)]),
            NullLogger<OutboxTableInitializer>.Instance
        );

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
                actualTypes.Add(
                    $"{reader.GetString(0)}.{reader.GetString(1)}",
                    reader.GetString(2)
                );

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
        params IInterceptor[] interceptors
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlVenueDbContext>().UseNpgsql(
            connectionString,
            provider =>
                provider.MigrationsAssembly(
                    typeof(PostgreSqlVenueDbContext).Assembly.GetName().Name
                )
        );
        if (interceptors.Length > 0)
        {
            options.AddInterceptors(interceptors);
        }

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        return new PostgreSqlVenueDbContext(
            options.Options,
            new DatabaseOptions
            {
                Mode = "Multi",
                Provider = "PostgreSql",
                ConnectionString = connectionString,
                EnableRetryOnFailure = false,
            },
            currentUser
        );
    }

    private static SqlServerVenueDbContext CreateSqlServerVenueContext(
        string connectionString,
        Guid tenantId,
        Guid actorId,
        params IInterceptor[] interceptors
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerVenueDbContext>().UseSqlServer(
            connectionString,
            provider =>
                provider.MigrationsAssembly(typeof(SqlServerVenueDbContext).Assembly.GetName().Name)
        );
        if (interceptors.Length > 0)
        {
            options.AddInterceptors(interceptors);
        }

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        return new SqlServerVenueDbContext(
            options.Options,
            new DatabaseOptions
            {
                Mode = "Multi",
                Provider = "SqlServer",
                ConnectionString = connectionString,
                EnableRetryOnFailure = false,
            },
            currentUser
        );
    }

    private static string RequireVenueScratchConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable("SCRIPE_VENUE_POSTGRESQL_TEST");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set SCRIPE_VENUE_POSTGRESQL_TEST to the approved disposable Venue PostgreSQL database."
            );
        }

        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback =
            string.Equals(parsed.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(parsed.Host, out var address) && IPAddress.IsLoopback(address));
        if (
            !isLoopback
            || !string.Equals(
                parsed.Database,
                "SCRIPE_SHARED_SF_VENUE_TEST",
                StringComparison.Ordinal
            )
        )
        {
            throw new InvalidOperationException(
                "Venue audit delivery acceptance requires the exact approved loopback scratch database."
            );
        }

        return connectionString;
    }

    private static string RequireVenueSqlServerScratchConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable("SCRIPE_VENUE_SQLSERVER_TEST");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set SCRIPE_VENUE_SQLSERVER_TEST to the approved disposable Venue SQL Server LocalDB database."
            );
        }

        var parsed = new SqlConnectionStringBuilder(connectionString);
        if (
            !parsed.DataSource.Contains(
                "(localdb)\\MSSQLLocalDB",
                StringComparison.OrdinalIgnoreCase
            )
            || !parsed.IntegratedSecurity
            || !string.Equals(
                parsed.InitialCatalog,
                "SCRIPE_SHARED_SF_VENUE_SQLSERVER_TEST",
                StringComparison.Ordinal
            )
        )
        {
            throw new InvalidOperationException(
                "Venue audit delivery acceptance requires the exact approved SQL Server LocalDB scratch database."
            );
        }

        return connectionString;
    }

    private static string GetErrorType(string? error) =>
        string.IsNullOrWhiteSpace(error) ? "none" : error.Split(':', 2)[0];
}

[Collection("Committed audit concurrency")]
public sealed class CommittedAuditConcurrencyPostgreSqlTests
{
    [ApiPostgreSqlScratchFact]
    public async Task Regular_audit_write_persists_via_the_configured_identity_context()
    {
        var connectionString = Environment.GetEnvironmentVariable(
            TestWebApplicationFactory.ConnectionVariable
        );
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        var auditId = Guid.NewGuid();
        var workerUser = Substitute.For<ICurrentUser>();
        workerUser.TenantId.Returns((Guid?)null);
        workerUser.ContextTenantId.Returns((Guid?)null);
        var options = new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
            .UseNpgsql(
                connectionString!,
                postgres =>
                    postgres.MigrationsAssembly(
                        typeof(PostgreSqlIdentityDbContext).Assembly.GetName().Name
                    )
            )
            .Options;
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Single",
            Provider = DatabaseProvider.PostgreSql.ToString(),
            ConnectionString = connectionString!,
            Schema = "identity",
        };
        var services = new ServiceCollection();
        services.AddScoped<IAuditDbContext>(_ => new PostgreSqlIdentityDbContext(
            options,
            databaseOptions,
            workerUser
        ));
        using var provider = services.BuildServiceProvider();
        var auditService = new AuditService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            workerUser,
            Substitute.For<IHttpContextInfo>(),
            Substitute.For<Microsoft.AspNetCore.SignalR.IHubContext<AuditHub, IAuditHubClient>>(),
            NullLogger<AuditService>.Instance
        );
        var log = new AuditLog
        {
            Id = auditId,
            EventType = AuditEventTypes.Request,
            Endpoint = "/synthetic/audit-schema-routing",
            TenantId = Guid.NewGuid(),
            Timestamp = DateTime.SpecifyKind(
                new DateTime(2026, 10, 20, 9, 0, 0),
                DateTimeKind.Unspecified
            ),
            IsSuccess = true,
        };

        try
        {
            await auditService.WriteLogAsync(log);

            await using var verification = new PostgreSqlIdentityDbContext(
                options,
                databaseOptions,
                workerUser
            );
            var persisted = await verification
                .AuditLogs.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleOrDefaultAsync(row => row.Id == auditId);
            Assert.NotNull(persisted);
            Assert.Equal(DateTimeKind.Utc, persisted.Timestamp.Kind);
            Assert.Equal("/synthetic/audit-schema-routing", persisted.Endpoint);
        }
        finally
        {
            await using var cleanup = new PostgreSqlIdentityDbContext(
                options,
                databaseOptions,
                workerUser
            );
            var rows = await cleanup
                .AuditLogs.IgnoreQueryFilters()
                .Where(row => row.Id == auditId)
                .ToListAsync();
            cleanup.AuditLogs.RemoveRange(rows);
            await cleanup.SaveChangesAsync();
        }
    }

    [ApiPostgreSqlScratchFact]
    public async Task Concurrent_committed_audit_delivery_with_same_event_id_persists_once()
    {
        var connectionString = Environment.GetEnvironmentVariable(
            TestWebApplicationFactory.ConnectionVariable
        );
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        var eventId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var entityId = Guid.NewGuid().ToString("D");
        var timestamp = DateTime.UtcNow;
        var readBarrier = new AuditLookupReadBarrier();
        var options = new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
            .UseNpgsql(
                connectionString!,
                postgres =>
                    postgres.MigrationsAssembly(
                        typeof(PostgreSqlIdentityDbContext).Assembly.GetName().Name
                    )
            )
            .AddInterceptors(readBarrier)
            .Options;
        var databaseOptions = new DatabaseOptions
        {
            Provider = DatabaseProvider.PostgreSql.ToString(),
            ConnectionString = connectionString!,
            Schema = "identity",
        };
        var workerUser = Substitute.For<ICurrentUser>();
        workerUser.TenantId.Returns((Guid?)null);
        workerUser.ContextTenantId.Returns((Guid?)null);

        var services = new ServiceCollection();
        services.AddScoped<IAuditDbContext>(_ => new PostgreSqlIdentityDbContext(
            options,
            databaseOptions,
            workerUser
        ));
        await using var provider = services.BuildServiceProvider();
        var auditService = new AuditService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            workerUser,
            Substitute.For<IHttpContextInfo>(),
            Substitute.For<Microsoft.AspNetCore.SignalR.IHubContext<AuditHub, IAuditHubClient>>(),
            NullLogger<AuditService>.Instance
        );

        AuditLog CreateAuditLog() =>
            new()
            {
                Id = eventId,
                EventType = "Create",
                EntityType = "OrganizationCore.Branch",
                EntityId = entityId,
                TenantId = tenantId,
                Timestamp = timestamp,
                IsSuccess = true,
                NewValues = "{\"name\":\"Synthetic concurrent audit acceptance\"}",
            };

        async Task DeliverAsync() =>
            await auditService.WriteCommittedEntityChangeAsync(CreateAuditLog());

        try
        {
            await Task.WhenAll(DeliverAsync(), DeliverAsync());
            Assert.True(readBarrier.BothInitialLookupsReached);

            await using var verificationContext = new PostgreSqlIdentityDbContext(
                options,
                databaseOptions,
                workerUser
            );
            var persisted = await verificationContext
                .AuditLogs.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(log => log.Id == eventId && log.TenantId == tenantId)
                .ToListAsync();

            var auditLog = Assert.Single(persisted);
            Assert.Equal(entityId, auditLog.EntityId);
            Assert.Equal("Create", auditLog.EventType);
            Assert.Equal(
                "{\"name\":\"Synthetic concurrent audit acceptance\"}",
                auditLog.NewValues
            );
        }
        finally
        {
            await using var cleanupContext = new PostgreSqlIdentityDbContext(
                options,
                databaseOptions,
                workerUser
            );
            var rows = await cleanupContext
                .AuditLogs.IgnoreQueryFilters()
                .Where(log => log.Id == eventId)
                .ToListAsync();
            cleanupContext.AuditLogs.RemoveRange(rows);
            await cleanupContext.SaveChangesAsync();
        }
    }
}

[CollectionDefinition("Identity PostgreSQL outbox migration", DisableParallelization = true)]
public sealed class IdentityPostgreSqlOutboxMigrationCollection;

[Collection("Identity PostgreSQL outbox migration")]
public sealed class IdentityPostgreSqlOutboxMigrationTests
{
    [ApiPostgreSqlScratchFact]
    public async Task Initial_migration_creates_identity_owned_outbox_and_inbox_tables()
    {
        var connectionString = RequireApprovedScratchConnection();
        var outboxId = Guid.NewGuid();
        var inboxEventId = Guid.NewGuid();
        var occurredOn = DateTime.UtcNow;

        await using var context = CreateContext(connectionString);
        await context.Database.MigrateAsync();

        Assert.Equal("identity", context.Model.FindEntityType(typeof(OutboxMessage))?.GetSchema());
        Assert.Equal("identity", context.Model.FindEntityType(typeof(InboxMessage))?.GetSchema());

        try
        {
            context.OutboxMessages.Add(
                new OutboxMessage
                {
                    Id = outboxId,
                    Type = "Synthetic.InitialMigrationAcceptance",
                    Content = "{}",
                    OccurredOn = occurredOn,
                }
            );
            context.InboxMessages.Add(
                new InboxMessage
                {
                    EventId = inboxEventId,
                    HandlerName = "Synthetic.InitialMigrationAcceptance",
                    ProcessedOn = occurredOn,
                }
            );
            await context.SaveChangesAsync();

            var outbox = await context
                .OutboxMessages.AsNoTracking()
                .SingleAsync(message => message.Id == outboxId);
            var inbox = await context
                .InboxMessages.AsNoTracking()
                .SingleAsync(message =>
                    message.EventId == inboxEventId
                    && message.HandlerName == "Synthetic.InitialMigrationAcceptance"
                );
            Assert.Equal("Synthetic.InitialMigrationAcceptance", outbox.Type);
            Assert.Null(outbox.ProcessedOn);
            Assert.Equal(inboxEventId, inbox.EventId);
        }
        finally
        {
            await context
                .OutboxMessages.Where(message => message.Id == outboxId)
                .ExecuteDeleteAsync();
            await context
                .InboxMessages.Where(message =>
                    message.EventId == inboxEventId
                    && message.HandlerName == "Synthetic.InitialMigrationAcceptance"
                )
                .ExecuteDeleteAsync();
        }
    }

    internal static PostgreSqlIdentityDbContext CreateContext(
        string connectionString,
        string mode = "Multi"
    )
    {
        var moduleConnectionString = new NpgsqlConnectionStringBuilder(connectionString)
        {
            SearchPath = "identity,public",
        }.ConnectionString;
        var options = new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
            .UseNpgsql(
                moduleConnectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(PostgreSqlIdentityDbContext).Assembly.GetName().Name
                    )
            )
            .Options;

        return new PostgreSqlIdentityDbContext(
            options,
            new DatabaseOptions { Provider = nameof(DatabaseProvider.PostgreSql), Mode = mode }
        );
    }

    internal static string RequireApprovedScratchConnection()
    {
        var value = Environment.GetEnvironmentVariable(
            TestWebApplicationFactory.ConnectionVariable
        );
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException(
                "Set the guarded API PostgreSQL scratch connection for migration acceptance."
            );

        var builder = new NpgsqlConnectionStringBuilder(value);
        var isLoopback =
            string.Equals(builder.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(builder.Host, out var address) && IPAddress.IsLoopback(address));
        if (
            !isLoopback
            || !string.Equals(
                builder.Database,
                "SCRIPE_SHARED_SF_API_TEST",
                StringComparison.Ordinal
            )
        )
            throw new InvalidOperationException(
                "Identity migration acceptance requires the exact local API scratch database."
            );

        return value;
    }
}

/// <summary>
/// Verifies the PostgreSQL Core initializer provisions a non-migration-owned queue in single-database
/// mode without starting the API host or migrating any PartyKernel context.
/// </summary>
public sealed class IdentityPostgreSqlOutboxInitializerTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public IdentityPostgreSqlOutboxInitializerTests(Xunit.Abstractions.ITestOutputHelper output)
    {
        _output = output;
    }

    [ApiPostgreSqlScratchFact]
    public async Task Single_database_mode_initializes_the_identity_outbox_schema_when_migrations_exclude_it()
    {
        var connectionString =
            IdentityPostgreSqlOutboxMigrationTests.RequireApprovedScratchConnection();
        var schema = $"s{Guid.NewGuid():N}";
        var log = new RecordingOutboxInitializerLogger();

        await using var initializerServices = new ServiceCollection()
            .AddScoped(_ => CreateContext(connectionString, schema))
            .BuildServiceProvider();

        var registry = new OutboxContextRegistry([
            new OutboxContextRegistration(typeof(OutboxInitializerProbeDbContext)),
        ]);
        var initializer = new OutboxTableInitializer(
            initializerServices.GetRequiredService<IServiceScopeFactory>(),
            registry,
            log
        );

        try
        {
            await initializer.StartAsync(CancellationToken.None);

            await using var verification = CreateProbeContext(connectionString, schema);
            var serverVersion = await verification
                .Database.SqlQueryRaw<string>(
                    "SELECT current_setting('server_version') AS \"Value\""
                )
                .SingleAsync();
            _output.WriteLine($"PostgreSQL server version: {serverVersion}");

            Assert.DoesNotContain(log.Levels, level => level >= LogLevel.Warning);
            Assert.True(await ExistsAsync(verification, schema, "outbox_messages"));
            Assert.True(await ExistsAsync(verification, schema, "inbox_messages"));
            Assert.True(
                await IndexExistsAsync(
                    verification,
                    schema,
                    $"IX_{schema}_OutboxMessages_ProcessedOn"
                )
            );
            Assert.True(
                await IndexExistsAsync(
                    verification,
                    schema,
                    $"IX_{schema}_InboxMessages_ProcessedOn"
                )
            );

            var timestampTypes = await verification
                .Database.SqlQueryRaw<string>(
                    """
                    SELECT data_type AS "Value"
                    FROM information_schema.columns
                    WHERE table_schema = {0}
                      AND ((table_name = 'outbox_messages' AND column_name IN ('occurred_on', 'processed_on'))
                        OR (table_name = 'inbox_messages' AND column_name = 'processed_on'))
                    ORDER BY table_name, column_name
                    """,
                    schema
                )
                .ToListAsync();

            Assert.Equal(3, timestampTypes.Count);
            Assert.All(timestampTypes, type => Assert.Equal("timestamp with time zone", type));
        }
        finally
        {
            // The schema name is generated in this test and contains only a fixed prefix plus a GUID.
            await using var cleanup = CreateProbeContext(connectionString, schema);
            await cleanup.Database.ExecuteSqlRawAsync(
                $"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE;"
            );
        }
    }

    private static OutboxInitializerProbeDbContext CreateContext(
        string connectionString,
        string schema
    ) => CreateProbeContext(connectionString, schema);

    private static OutboxInitializerProbeDbContext CreateProbeContext(
        string connectionString,
        string schema
    )
    {
        var options = new DbContextOptionsBuilder<OutboxInitializerProbeDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new OutboxInitializerProbeDbContext(
            options,
            new DatabaseOptions { Provider = nameof(DatabaseProvider.PostgreSql), Mode = "Single" },
            schema
        );
    }

    private static Task<bool> ExistsAsync(DbContext context, string schema, string table) =>
        context
            .Database.SqlQueryRaw<bool>(
                """
                SELECT EXISTS (
                    SELECT 1 FROM information_schema.tables
                    WHERE table_schema = {0} AND table_name = {1}
                ) AS "Value"
                """,
                schema,
                table
            )
            .SingleAsync();

    private static Task<bool> IndexExistsAsync(DbContext context, string schema, string index) =>
        context
            .Database.SqlQueryRaw<bool>(
                """
                SELECT EXISTS (
                    SELECT 1 FROM pg_indexes
                    WHERE schemaname = {0} AND indexname = {1}
                ) AS "Value"
                """,
                schema,
                index
            )
            .SingleAsync();

    private sealed class RecordingOutboxInitializerLogger : ILogger<OutboxTableInitializer>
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

    private sealed class OutboxInitializerProbeDbContext(
        DbContextOptions<OutboxInitializerProbeDbContext> options,
        DatabaseOptions databaseOptions,
        string schema
    ) : BaseDbContext(options, databaseOptions)
    {
        protected override string? ModuleName => "OutboxInitializerProbe";
        protected override string? Schema => schema;
        protected override bool IncludeOutboxInMigrations => false;
    }
}

internal sealed class AuditLookupReadBarrier : DbCommandInterceptor
{
    private readonly TaskCompletionSource _bothLookupsReached = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );
    private int _auditLookupCount;

    public bool BothInitialLookupsReached => _bothLookupsReached.Task.IsCompletedSuccessfully;

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default
    )
    {
        var sql = command.CommandText.TrimStart();
        if (
            sql.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)
            && sql.Contains("audit_logs", StringComparison.OrdinalIgnoreCase)
        )
        {
            if (Interlocked.Increment(ref _auditLookupCount) == 2)
                _bothLookupsReached.TrySetResult();

            await _bothLookupsReached.Task.WaitAsync(cancellationToken);
        }

        return result;
    }
}

internal sealed class OutboxProcessorFailureLogger : ILogger<OutboxProcessorJob>
{
    public List<string> Failures { get; } = [];
    public List<string> Entries { get; } = [];
    public List<Exception?> Exceptions { get; } = [];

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
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(TestWebApplicationFactory.ConnectionVariable)
            )
        )
        {
            Skip = "Requires the explicitly configured disposable API PostgreSQL scratch database.";
        }
    }
}

public sealed class VenueSqlServerScratchFactAttribute : FactAttribute
{
    public VenueSqlServerScratchFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("SCRIPE_VENUE_SQLSERVER_TEST")
            )
        )
        {
            Skip =
                "Requires the explicitly configured disposable Venue SQL Server LocalDB scratch database.";
        }
    }
}

/// <summary>Simulates a lost publish acknowledgment after the receiver's database commit.</summary>
internal sealed class FailOnceAfterCommitDomainEventPublisher(
    IDomainEventPublisher inner,
    Guid targetEventId,
    string sensitiveSentinel
) : IDomainEventPublisher
{
    private int _shouldFail = 1;

    public async Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default)
        where TEvent : IDomainEvent
    {
        await inner.PublishAsync(domainEvent, ct);
        if (
            domainEvent is EntityChangeAuditCommittedEvent auditEvent
            && auditEvent.EventId == targetEventId
            && Interlocked.Exchange(ref _shouldFail, 0) == 1
        )
        {
            throw new TimeoutException(
                $"Synthetic acknowledgment loss {sensitiveSentinel} after central audit commit."
            );
        }
    }

    public Task PublishAllAsync(
        IEnumerable<IDomainEvent> domainEvents,
        CancellationToken ct = default
    ) => inner.PublishAllAsync(domainEvents, ct);
}
