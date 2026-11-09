using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Infrastructure.Database;
using Core.Infrastructure.Hubs;
using Core.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Venue.Application.Tests.Persistence;

/// <summary>
/// Verifies idempotent central audit delivery from a tenantless background worker scope.
/// </summary>
public sealed class CommittedEntityAuditDeliveryTests
{
    /// <summary>Finds the existing tenant audit row without granting the worker broad tenant visibility.</summary>
    [Fact]
    public async Task Redelivery_is_idempotent_when_worker_has_no_tenant_context()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AuditDeliveryDbContext>()
            .UseSqlite(connection)
            .Options;
        var workerUser = Substitute.For<ICurrentUser>();
        workerUser.TenantId.Returns((Guid?)null);
        workerUser.ContextTenantId.Returns((Guid?)null);

        await using (
            var setup = new AuditDeliveryDbContext(options, new DatabaseOptions(), workerUser)
        )
            await setup.Database.EnsureCreatedAsync();

        var services = new ServiceCollection();
        services.AddScoped<IAuditDbContext>(_ => new AuditDeliveryDbContext(
            options,
            new DatabaseOptions(),
            workerUser
        ));
        await using var provider = services.BuildServiceProvider();

        var service = new AuditService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            workerUser,
            Substitute.For<IHttpContextInfo>(),
            Substitute.For<Microsoft.AspNetCore.SignalR.IHubContext<AuditHub, IAuditHubClient>>(),
            NullLogger<AuditService>.Instance
        );

        var auditLog = new AuditLog
        {
            Id = Guid.NewGuid(),
            EventType = "Create",
            EntityType = "Organization",
            EntityId = Guid.NewGuid().ToString("D"),
            TenantId = Guid.NewGuid(),
            Timestamp = DateTime.UtcNow,
            IsSuccess = true,
        };

        await service.WriteCommittedEntityChangeAsync(auditLog);
        await service.WriteCommittedEntityChangeAsync(auditLog);

        await using var verification = new AuditDeliveryDbContext(
            options,
            new DatabaseOptions(),
            workerUser
        );
        var persisted = await verification
            .AuditLogs.IgnoreQueryFilters()
            .Where(row => row.Id == auditLog.Id && row.TenantId == auditLog.TenantId)
            .ToListAsync();

        Assert.Single(persisted);
    }

    private sealed class AuditDeliveryDbContext(
        DbContextOptions<AuditDeliveryDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser currentUser
    ) : BaseDbContext(options, databaseOptions, currentUser), IAuditDbContext
    {
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            ApplyTenantFilters(modelBuilder);
        }
    }
}
