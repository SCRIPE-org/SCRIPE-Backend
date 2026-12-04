using System.Net;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using TestCommon.Authorization;
using Xunit.Abstractions;

namespace Hrms.Application.Tests.Persistence;

/// <summary>
/// Real-provider checks for HRMS-owned entity audit outbox behavior.
/// </summary>
public sealed class HrmsPostgreSqlAuditAcceptanceTests
{
    public const string ConnectionVariable = "SCRIPE_HRMS_POSTGRESQL_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_API_TEST";
    private readonly ITestOutputHelper _output;

    public HrmsPostgreSqlAuditAcceptanceTests(ITestOutputHelper output) => _output = output;

    [PostgreSqlScratchFact]
    public async Task Failed_save_retry_coalesces_the_committed_audit_snapshot_in_hrms_context()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable)!;
        AssertApprovedConnection(connectionString);
        var tenantId = Guid.NewGuid();
        var staffMemberId = Guid.NewGuid();
        var initialJobTitle = $"Initial-{Guid.NewGuid():N}";
        var committedJobTitle = $"Committed-{Guid.NewGuid():N}";
        var currentUser = FakeCurrentUser.Authenticated().ForTenant(tenantId);
        using var services = new ServiceCollection()
            .AddSingleton<ICurrentUser>(currentUser)
            .BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var failureInterceptor = new FailOnceStaffMemberSaveInterceptor(staffMemberId);
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };
        var options = new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>()
            .UseNpgsql(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(PostgreSqlHrmsDbContext).Assembly.GetName().Name
                    )
            )
            .AddInterceptors(auditInterceptor, transactionInterceptor, failureInterceptor)
            .Options;
        var fixtureReady = false;

        try
        {
            await using (
                var migrationContext = new PostgreSqlHrmsDbContext(
                    options,
                    databaseOptions,
                    currentUser
                )
            )
            {
                await migrationContext.Database.MigrateAsync();
                await migrationContext.Database.OpenConnectionAsync();
                try
                {
                    _output.WriteLine(
                        $"postgresql_server_version={migrationContext.Database.GetDbConnection().ServerVersion}"
                    );
                }
                finally
                {
                    await migrationContext.Database.CloseConnectionAsync();
                }
            }

            using (
                var initializerServices = new ServiceCollection()
                    .AddScoped<PostgreSqlHrmsDbContext>(_ => new PostgreSqlHrmsDbContext(
                        options,
                        databaseOptions,
                        currentUser
                    ))
                    .BuildServiceProvider()
            )
            {
                var initializer = new OutboxTableInitializer(
                    initializerServices.GetRequiredService<IServiceScopeFactory>(),
                    new OutboxContextRegistry([
                        new OutboxContextRegistration(typeof(PostgreSqlHrmsDbContext)),
                    ]),
                    NullLogger<OutboxTableInitializer>.Instance
                );
                await initializer.EnsureAllTablesAsync();
            }
            fixtureReady = true;

            await using (
                var context = new PostgreSqlHrmsDbContext(options, databaseOptions, currentUser)
            )
            {
                var staffMember = new StaffMember
                {
                    Id = staffMemberId,
                    TenantId = tenantId,
                    FirstName = "Synthetic audit acceptance",
                    LastName = "Doe",
                    JobTitle = initialJobTitle,
                    IsActive = true,
                };
                context.StaffMembers.Add(staffMember);
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    context.SaveChangesAsync()
                );

                staffMember.JobTitle = committedJobTitle;
                await context.SaveChangesAsync();
            }

            await using var verification = new PostgreSqlHrmsDbContext(
                options,
                databaseOptions,
                currentUser
            );
            var persistedStaffMember = await verification
                .StaffMembers.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(staff => staff.Id == staffMemberId);
            Assert.Equal(committedJobTitle, persistedStaffMember.JobTitle);

            var auditMessages = await verification
                .OutboxMessages.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(message =>
                    message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                )
                .ToListAsync();
            var matching = Assert.Single(
                auditMessages.Select(message => new
                {
                    Message = message,
                    Event = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                        message.Content,
                        new JsonSerializerOptions
                        {
                            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                        }
                    ),
                }),
                item => item.Event?.AuditLog.EntityId == staffMemberId.ToString("D")
            );

            Assert.Equal(matching.Event!.EventId, matching.Message.Id);
            Assert.Equal("Create", matching.Event.AuditLog.EventType);
            Assert.Contains(committedJobTitle, matching.Event.AuditLog.NewValues);
            Assert.DoesNotContain(initialJobTitle, matching.Event.AuditLog.NewValues);
        }
        finally
        {
            if (fixtureReady)
            {
                await using var cleanup = new PostgreSqlHrmsDbContext(
                    options,
                    databaseOptions,
                    currentUser
                );
                var eventMessages = await cleanup
                    .OutboxMessages.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(message =>
                        message.Type
                        == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                    )
                    .ToListAsync();
                var eventIds = eventMessages
                    .Where(message =>
                        JsonSerializer
                            .Deserialize<EntityChangeAuditCommittedEvent>(
                                message.Content,
                                new JsonSerializerOptions
                                {
                                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                                }
                            )
                            ?.AuditLog.EntityId == staffMemberId.ToString("D")
                    )
                    .Select(message => message.Id)
                    .ToArray();
                if (eventIds.Length > 0)
                    await cleanup
                        .OutboxMessages.IgnoreQueryFilters()
                        .Where(message => eventIds.Contains(message.Id))
                        .ExecuteDeleteAsync();

                await cleanup
                    .StaffMembers.IgnoreQueryFilters()
                    .Where(staff => staff.Id == staffMemberId)
                    .ExecuteDeleteAsync();
            }
        }
    }

    private static void AssertApprovedConnection(string connectionString)
    {
        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        var host = parsed.Host;
        var isLoopback =
            string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address);

        Assert.True(isLoopback, "The HRMS PostgreSQL acceptance target must be loopback.");
        Assert.Equal(ApprovedDatabase, parsed.Database);
    }

    private sealed class FailOnceStaffMemberSaveInterceptor(Guid staffMemberId)
        : SaveChangesInterceptor
    {
        private int _failed;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (
                eventData
                    .Context?.ChangeTracker.Entries<StaffMember>()
                    .Any(entry =>
                        entry.Entity.Id == staffMemberId && entry.State == EntityState.Added
                    ) == true
                && Interlocked.Exchange(ref _failed, 1) == 0
            )
            {
                throw new InvalidOperationException(
                    "Synthetic pre-write failure for HRMS audit retry acceptance."
                );
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class PostgreSqlScratchFactAttribute : FactAttribute
    {
        public PostgreSqlScratchFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
                Skip =
                    $"Set {ConnectionVariable} to run against the approved loopback scratch database.";
        }
    }
}
