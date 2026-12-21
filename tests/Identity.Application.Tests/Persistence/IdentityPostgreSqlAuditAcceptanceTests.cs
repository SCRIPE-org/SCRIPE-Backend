using System.Net;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NSubstitute;

namespace Identity.Application.Tests.Persistence;

/// <summary>
/// Exercises central Identity audit capture on the real PostgreSQL provider using only an explicitly
/// approved local scratch database. The test migrates Identity alone and writes synthetic rows.
/// </summary>
[Collection("IdentityPostgreSqlApi")]
public sealed class IdentityPostgreSqlAuditAcceptanceTests
{
    private const string ConnectionVariable = "SCRIPE_IDENTITY_POSTGRESQL_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_API_TEST";

    /// <summary>
    /// A failed pre-write save followed by a same-context retry persists one stable audit event with
    /// the final entity snapshot in the Identity-owned transactional outbox.
    /// </summary>
    [IdentityPostgreSqlFact]
    public async Task Failed_save_retry_coalesces_audit_snapshot_in_identity_context()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var role = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = $"Synthetic failed-save role {Guid.NewGuid():N}",
            NameAr = "اختبار دور",
            Code = $"synthetic-audit-retry-{Guid.NewGuid():N}",
            IsDeletable = true,
        };
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        using var services = new ServiceCollection()
            .AddSingleton<ICurrentUser>(currentUser)
            .BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var failureInterceptor = new FailOnceRoleSaveInterceptor(role.Id);
        try
        {
            await using (var migrationContext = CreateContext(connectionString, currentUser))
            {
                await migrationContext.Database.MigrateAsync();
            }

            await using (
                var context = CreateContext(
                    connectionString,
                    currentUser,
                    auditInterceptor,
                    transactionInterceptor,
                    failureInterceptor
                )
            )
            {
                context.Roles.Add(role);
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    context.SaveChangesAsync()
                );

                role.NameEn = $"Latest committed role snapshot {role.Id:N}";
                await context.SaveChangesAsync();
            }

            await using var verification = CreateContext(connectionString, currentUser);
            var persistedRole = await verification
                .Roles.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.Id == role.Id);
            Assert.Equal($"Latest committed role snapshot {role.Id:N}", persistedRole.NameEn);

            var auditMessages = await verification
                .OutboxMessages.AsNoTracking()
                .Where(message =>
                    message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                )
                .ToListAsync();
            var matchingMessages = auditMessages
                .Select(message => new
                {
                    Message = message,
                    Event = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                        message.Content,
                        new JsonSerializerOptions
                        {
                            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                        }
                    ),
                })
                .Where(item => item.Event?.AuditLog.EntityId == role.Id.ToString("D"))
                .ToArray();

            var matching = Assert.Single(matchingMessages);
            Assert.Equal(matching.Event!.EventId, matching.Message.Id);
            Assert.Equal("Create", matching.Event.AuditLog.EventType);
            Assert.Contains(
                $"Latest committed role snapshot {role.Id:N}",
                matching.Event.AuditLog.NewValues
            );
            Assert.DoesNotContain("Synthetic failed-save role", matching.Event.AuditLog.NewValues);
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, currentUser);
            var auditMessages = await cleanup
                .OutboxMessages.AsNoTracking()
                .Where(message =>
                    message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                )
                .ToListAsync();
            var auditEventIds = auditMessages
                .Where(message =>
                    JsonSerializer
                        .Deserialize<EntityChangeAuditCommittedEvent>(
                            message.Content,
                            new JsonSerializerOptions
                            {
                                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                            }
                        )
                        ?.AuditLog.EntityId == role.Id.ToString("D")
                )
                .Select(message => message.Id)
                .ToArray();
            if (auditEventIds.Length > 0)
            {
                await cleanup
                    .OutboxMessages.Where(message => auditEventIds.Contains(message.Id))
                    .ExecuteDeleteAsync();
            }

            await cleanup
                .Roles.IgnoreQueryFilters()
                .Where(row => row.Id == role.Id)
                .ExecuteDeleteAsync();
        }
    }

    private static PostgreSqlIdentityDbContext CreateContext(
        string connectionString,
        ICurrentUser currentUser,
        params IInterceptor[] interceptors
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
            .UseNpgsql(connectionString)
            .AddInterceptors(interceptors)
            .Options;

        return new PostgreSqlIdentityDbContext(
            options,
            new DatabaseOptions
            {
                Mode = "Single",
                Provider = "PostgreSql",
                ConnectionString = connectionString,
                EnableRetryOnFailure = false,
            },
            currentUser
        );
    }

    private static string RequireApprovedConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved loopback PostgreSQL scratch database."
            );
        }

        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback =
            string.Equals(parsed.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(parsed.Host, out var address) && IPAddress.IsLoopback(address));
        if (
            !isLoopback
            || !string.Equals(parsed.Database, ApprovedDatabase, StringComparison.Ordinal)
        )
        {
            throw new InvalidOperationException(
                "Identity audit acceptance requires the exact approved loopback scratch database."
            );
        }

        return connectionString;
    }

    private sealed class FailOnceRoleSaveInterceptor(Guid roleId) : SaveChangesInterceptor
    {
        private int _hasFailed;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            var isTargetRoleAdded =
                eventData
                    .Context?.ChangeTracker.Entries<Role>()
                    .Any(entry => entry.State == EntityState.Added && entry.Entity.Id == roleId)
                == true;

            if (isTargetRoleAdded && Interlocked.Exchange(ref _hasFailed, 1) == 0)
            {
                throw new InvalidOperationException(
                    "Synthetic Identity save failure before database write."
                );
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}

public sealed class IdentityPostgreSqlFactAttribute : FactAttribute
{
    public IdentityPostgreSqlFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("SCRIPE_IDENTITY_POSTGRESQL_TEST")
            )
        )
        {
            Skip =
                "Set SCRIPE_IDENTITY_POSTGRESQL_TEST to run against the approved loopback scratch database.";
        }
    }
}
