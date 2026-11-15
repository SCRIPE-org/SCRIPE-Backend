using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Infrastructure.Persistence.Repositories;
using Core.Infrastructure.Services;
using Identity.Application.Queries.Account;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Verifies database-level activity log filtering and bounded pagination enforcement for Account activity queries.
/// </summary>
public sealed class AccountActivityFilterTests
{
    private readonly SovereignAccountTestContext _ctx = new();

    /// <summary>
    /// Verifies <see cref="AuditLogRepository.GetSecurityEventsForUserAsync(Guid, int, int, string?, string?, CancellationToken)"/>
    /// filters by search and category in the database query before applying Take(pageSize), and verifies
    /// <see cref="GetAccountActivityQueryHandler"/> forwards bounded parameters.
    /// </summary>
    [Fact]
    public async Task GetAccountActivity_ShouldFilterInDatabaseBeforeTakingPageSize()
    {
        var userId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<InMemoryAuditDbContext>()
            .UseInMemoryDatabase($"AuditFilter_{Guid.NewGuid():N}")
            .Options;

        await using var db = new InMemoryAuditDbContext(options);
        var now = DateTime.UtcNow;

        // 15 newer Mutation records + 2 older PasswordChanged records (total > pageSize 5).
        for (var i = 0; i < 15; i++)
        {
            db.AuditLogs.Add(
                new AuditLog
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    EventType = AuditEventTypes.ProfileUpdated,
                    HttpMethod = "PUT",
                    Endpoint = $"/api/v1/account/dossier/{i}",
                    Timestamp = now.AddMinutes(-i),
                    StatusCode = 200,
                }
            );
        }

        db.AuditLogs.Add(
            new AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                EventType = AuditEventTypes.PasswordChanged,
                HttpMethod = "POST",
                Endpoint = "/api/v1/account/security/password",
                Timestamp = now.AddMinutes(-30),
                StatusCode = 200,
            }
        );
        db.AuditLogs.Add(
            new AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                EventType = AuditEventTypes.PasswordReset,
                HttpMethod = "POST",
                Endpoint = "/api/v1/auth/reset",
                Timestamp = now.AddMinutes(-31),
                StatusCode = 200,
            }
        );
        await db.SaveChangesAsync();

        var repo = new AuditLogRepository(db);
        _ctx.CurrentUser.Id.Returns(userId);
        var handler = new GetAccountActivityQueryHandler(_ctx.CurrentUser, repo, _ctx.IdEncryption, _ctx.Localizer);

        var result = await handler.Handle(
            new GetAccountActivityQuery(Search: "Password", Category: "Security", PageSize: 5),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.TotalEntries);
        Assert.Equal(2, result.Value.SecurityEventsCount);
        Assert.All(result.Value.Entries, e => Assert.Contains("Password", e.EventType));

        // Verify pageSize > 100 is clamped to 100 when forwarded to IAuditLogRepository.
        var mockRepo = Substitute.For<IAuditLogRepository>();
        mockRepo
            .GetSecurityEventsForUserAsync(userId, 1, 100, "Sudo", "Security", Arg.Any<CancellationToken>())
            .Returns(Array.Empty<AuditLog>());
        var forwardingHandler = new GetAccountActivityQueryHandler(
            _ctx.CurrentUser,
            mockRepo,
            _ctx.IdEncryption,
            _ctx.Localizer
        );
        await forwardingHandler.Handle(new GetAccountActivityQuery("Sudo", "Security", 500), CancellationToken.None);
        await mockRepo
            .Received(1)
            .GetSecurityEventsForUserAsync(userId, 1, 100, "Sudo", "Security", Arg.Any<CancellationToken>());
    }
}
