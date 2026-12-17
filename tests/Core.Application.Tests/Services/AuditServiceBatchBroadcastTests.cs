using Core.Application.Abstractions;
using Core.Application.DTOs;
using Core.Domain.Entities;
using Core.Infrastructure.Hubs;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Core.Application.Tests.Services;

/// <summary>
/// Regression tests verifying <see cref="AuditService.WriteLogsAsync"/> broadcasts each 500-entry
/// batch immediately after its own <c>SaveChangesAsync</c> succeeds so committed batches emit
/// notifications even if a later chunk fails without broadcasting uncommitted entries.
/// </summary>
public sealed class AuditServiceBatchBroadcastTests
{
    [Fact]
    public async Task WriteLogsAsync_WhenSecondChunkFails_BroadcastsFirstCommittedChunkAndSkipsSecond()
    {
        var committedIds = new List<Guid>();
        var failingContext = new TwoChunkFailingAuditDbContext(committedIds);

        var services = new ServiceCollection();
        services.AddScoped<IAuditDbContext>(_ => failingContext);
        await using var provider = services.BuildServiceProvider();

        var broadcastLogIds = new List<string>();
        var allClients = Substitute.For<IAuditHubClient>();
        allClients
            .AuditEvent(
                Arg.Do<AuditEventDto>(dto => broadcastLogIds.Add(dto.EntityId ?? string.Empty))
            )
            .Returns(Task.CompletedTask);

        var hubClients = Substitute.For<IHubClients<IAuditHubClient>>();
        hubClients.Group(Arg.Any<string>()).Returns(allClients);

        var hubContext = Substitute.For<IHubContext<AuditHub, IAuditHubClient>>();
        hubContext.Clients.Returns(hubClients);

        var service = new AuditService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ICurrentUser>(),
            Substitute.For<IHttpContextInfo>(),
            hubContext,
            NullLogger<AuditService>.Instance
        );

        var logs = Enumerable
            .Range(0, 502)
            .Select(i => new AuditLog
            {
                Id = Guid.NewGuid(),
                EventType = "VenueOperationalScopeOverrideUsed",
                EntityType = "OperationalScopeTarget",
                EntityId = i.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Timestamp = DateTime.UtcNow,
                IsSuccess = true,
            })
            .ToList();

        await service.WriteLogsAsync(logs, CancellationToken.None);

        Assert.Equal(500, committedIds.Count);
        Assert.Equal(500, broadcastLogIds.Count);
        Assert.DoesNotContain("500", broadcastLogIds);
        Assert.DoesNotContain("501", broadcastLogIds);
    }

    private sealed class TwoChunkFailingAuditDbContext(List<Guid> committedIds)
        : DbContext(
            new DbContextOptionsBuilder<TwoChunkFailingAuditDbContext>()
                .UseInMemoryDatabase($"audit-chunk-{Guid.NewGuid():N}")
                .Options
        ),
            IAuditDbContext
    {
        private int _saveCallCount;

        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

        public override Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            _saveCallCount++;
            if (_saveCallCount == 2)
                throw new InvalidOperationException("Simulated second-chunk persistence failure");

            var pending = ChangeTracker.Entries<AuditLog>().Select(e => e.Entity).ToList();
            committedIds.AddRange(pending.Select(p => p.Id));
            return Task.FromResult(pending.Count);
        }
    }
}
