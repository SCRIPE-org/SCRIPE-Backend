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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PersonalSecurityHistory_SeparatesActorsBeforeCountingAndPaging(bool paged)
    {
        var options = new DbContextOptionsBuilder<InMemoryAuditDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        await using var db = new InMemoryAuditDbContext(options);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var tenant = Guid.NewGuid();
        var sharedId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var operational = new AuditLog
        {
            UserId = sharedId,
            TenantId = tenant,
            IsOperationalUser = true,
            EventType = AuditEventTypes.PasswordChanged,
            Timestamp = now.AddMinutes(-1),
        };
        db.AuditLogs.AddRange(
            operational,
            new AuditLog
            {
                UserId = sharedId,
                TenantId = tenant,
                IsOperationalUser = false,
                EventType = AuditEventTypes.PasswordChanged,
                Metadata = "customer-only",
                Timestamp = now,
            }
        );
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var repository = new AuditLogRepository(db);
        AuditLog entry;
        if (paged)
        {
            var result = await repository.GetSecurityEventsForUserPagedAsync(
                sharedId,
                1,
                1,
                null,
                null,
                null,
                null
            );
            Assert.Equal(1, result.TotalCount);
            entry = Assert.Single(result.Items);
        }
        else
        {
            entry = Assert.Single(await repository.GetSecurityEventsForUserAsync(sharedId, 1, 1));
        }
        Assert.Equal(operational.Id, entry.Id);
        Assert.True(entry.IsOperationalUser);
        Assert.Null(entry.Metadata);
        Assert.Equal(2, await db.AuditLogs.CountAsync());
    }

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
                    IsOperationalUser = true,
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
                IsOperationalUser = true,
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
                IsOperationalUser = true,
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
        var handler = new GetAccountActivityQueryHandler(
            _ctx.CurrentUser,
            repo,
            _ctx.IdEncryption,
            _ctx.Localizer
        );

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
            .GetSecurityEventsForUserAsync(
                userId,
                1,
                100,
                "Sudo",
                "Security",
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<AuditLog>());
        var forwardingHandler = new GetAccountActivityQueryHandler(
            _ctx.CurrentUser,
            mockRepo,
            _ctx.IdEncryption,
            _ctx.Localizer
        );
        await forwardingHandler.Handle(
            new GetAccountActivityQuery("Sudo", "Security", 500),
            CancellationToken.None
        );
        await mockRepo
            .Received(1)
            .GetSecurityEventsForUserAsync(
                userId,
                1,
                100,
                "Sudo",
                "Security",
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies UTC date-range filtering (<see cref="GetAccountActivityQuery.FromUtc"/> /
    /// <see cref="GetAccountActivityQuery.ToUtc"/>), server pagination metadata (<c>Page</c>,
    /// <c>TotalCount</c>, <c>HasMore</c>), and honest preservation of null telemetry (<c>CorrelationId</c>,
    /// <c>IpAddress</c>, <c>UserAgent</c>) without synthetic placeholders.
    /// </summary>
    [Fact]
    public async Task GetAccountActivity_ShouldFilterByUtcWindowPaginateAndPreserveHonestTelemetry()
    {
        var userId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<InMemoryAuditDbContext>()
            .UseInMemoryDatabase($"AuditWindow_{Guid.NewGuid():N}")
            .Options;

        await using var db = new InMemoryAuditDbContext(options);
        var windowStart = new DateTime(2026, 11, 10, 10, 0, 0, DateTimeKind.Utc);
        var windowEnd = windowStart.AddHours(2);

        // 1 record before window, 5 records inside inclusive window, 1 record after window.
        db.AuditLogs.Add(
            new AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                IsOperationalUser = true,
                EventType = "Account.BeforeWindow",
                HttpMethod = "POST",
                Endpoint = "/api/v1/account/dossier",
                Timestamp = windowStart.AddSeconds(-1),
                StatusCode = 200,
            }
        );

        for (var i = 0; i < 5; i++)
        {
            db.AuditLogs.Add(
                new AuditLog
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    IsOperationalUser = true,
                    EventType = $"Account.InWindow.{i}",
                    HttpMethod = "POST",
                    Endpoint = $"/api/v1/account/security/{i}",
                    Timestamp = windowStart.AddMinutes(i * 30), // covers exact windowStart (i=0) through exact windowEnd (i=4)
                    StatusCode = 200,
                    IpAddress = i == 4 ? "10.24.8.15" : null,
                    UserAgent = i == 4 ? "Mozilla/5.0 UnitTest" : null,
                    CorrelationId = i == 4 ? "trace-real-004" : null,
                }
            );
        }

        db.AuditLogs.Add(
            new AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                IsOperationalUser = true,
                EventType = "Account.AfterWindow",
                HttpMethod = "POST",
                Endpoint = "/api/v1/account/dossier",
                Timestamp = windowEnd.AddSeconds(1),
                StatusCode = 200,
            }
        );

        await db.SaveChangesAsync();

        var repo = new AuditLogRepository(db);
        _ctx.CurrentUser.Id.Returns(userId);
        var handler = new GetAccountActivityQueryHandler(
            _ctx.CurrentUser,
            repo,
            _ctx.IdEncryption,
            _ctx.Localizer
        );

        var page1 = await handler.Handle(
            new GetAccountActivityQuery(
                Search: null,
                Category: null,
                PageSize: 2,
                Page: 1,
                FromUtc: windowStart,
                ToUtc: windowEnd
            ),
            CancellationToken.None
        );

        Assert.True(page1.IsSuccess);
        Assert.Equal(1, page1.Value.Page);
        Assert.Equal(2, page1.Value.PageSize);
        Assert.Equal(5, page1.Value.TotalCount);
        Assert.True(page1.Value.HasMore);
        Assert.Equal(2, page1.Value.Entries.Count);

        // Most recent item (i=4, exact ToUtc) carries real telemetry; older items remain honestly null.
        Assert.Equal("Account.InWindow.4", page1.Value.Entries[0].EventType);
        Assert.Equal("trace-real-004", page1.Value.Entries[0].CorrelationId);
        Assert.Equal("10.24.8.15", page1.Value.Entries[0].IpAddress);
        Assert.Equal("Mozilla/5.0 UnitTest", page1.Value.Entries[0].UserAgent);

        Assert.Equal("Account.InWindow.3", page1.Value.Entries[1].EventType);
        Assert.Null(page1.Value.Entries[1].CorrelationId);
        Assert.Null(page1.Value.Entries[1].IpAddress);
        Assert.Null(page1.Value.Entries[1].UserAgent);

        var page3 = await handler.Handle(
            new GetAccountActivityQuery(
                Search: null,
                Category: null,
                PageSize: 2,
                Page: 3,
                FromUtc: windowStart,
                ToUtc: windowEnd
            ),
            CancellationToken.None
        );

        Assert.True(page3.IsSuccess);
        Assert.Equal(3, page3.Value.Page);
        Assert.Equal(5, page3.Value.TotalCount);
        Assert.False(page3.Value.HasMore);
        Assert.Single(page3.Value.Entries);
        Assert.Equal("Account.InWindow.0", page3.Value.Entries[0].EventType);
    }

    /// <summary>
    /// Verifies server-side outcome filtering (<c>ALL</c>, <c>SUCCESS</c>, <c>FAILURE</c>) in
    /// <see cref="AuditLogRepository"/> + <see cref="GetAccountActivityQueryHandler"/> accurately
    /// updates <c>TotalCount</c>, <c>HasMore</c>, and paged slices across multiple pages.
    /// </summary>
    [Fact]
    public async Task GetAccountActivity_ShouldFilterByOutcomeInDatabaseAndPreservePagination()
    {
        var userId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<InMemoryAuditDbContext>()
            .UseInMemoryDatabase($"AuditOutcome_{Guid.NewGuid():N}")
            .Options;

        await using var db = new InMemoryAuditDbContext(options);
        var baseUtc = new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);

        // Interleave 4 success entries and 3 failure entries (StatusCode >= 400, IsSuccess=false, and failure event).
        for (var i = 0; i < 4; i++)
        {
            db.AuditLogs.Add(
                new AuditLog
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    IsOperationalUser = true,
                    EventType = $"Account.Success.{i}",
                    HttpMethod = "POST",
                    Endpoint = $"/api/v1/account/ok/{i}",
                    Timestamp = baseUtc.AddMinutes(-i * 2),
                    StatusCode = 200,
                    IsSuccess = true,
                }
            );
        }

        db.AuditLogs.Add(
            new AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                IsOperationalUser = true,
                EventType = "Account.HttpForbidden",
                HttpMethod = "POST",
                Endpoint = "/api/v1/account/security",
                Timestamp = baseUtc.AddMinutes(-1),
                StatusCode = 403,
                IsSuccess = false,
            }
        );
        db.AuditLogs.Add(
            new AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                IsOperationalUser = true,
                EventType = "Account.SudoVerificationFailed",
                HttpMethod = "POST",
                Endpoint = "/api/v1/auth/sudo/verify",
                Timestamp = baseUtc.AddMinutes(-3),
                StatusCode = null,
                IsSuccess = true,
            }
        );
        db.AuditLogs.Add(
            new AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                IsOperationalUser = true,
                EventType = AuditEventTypes.LoginFailed,
                HttpMethod = "POST",
                Endpoint = "/api/v1/auth/login",
                Timestamp = baseUtc.AddMinutes(-5),
                StatusCode = 401,
                IsSuccess = false,
            }
        );

        await db.SaveChangesAsync();

        var repo = new AuditLogRepository(db);
        _ctx.CurrentUser.Id.Returns(userId);
        var handler = new GetAccountActivityQueryHandler(
            _ctx.CurrentUser,
            repo,
            _ctx.IdEncryption,
            _ctx.Localizer
        );

        // FAILURE page 1 (pageSize 2 of 3 total failures -> HasMore = true)
        var failPage1 = await handler.Handle(
            new GetAccountActivityQuery(PageSize: 2, Page: 1, Outcome: "FAILURE"),
            CancellationToken.None
        );
        Assert.True(failPage1.IsSuccess);
        Assert.Equal(3, failPage1.Value.TotalCount);
        Assert.True(failPage1.Value.HasMore);
        Assert.Equal(2, failPage1.Value.Entries.Count);
        Assert.All(failPage1.Value.Entries, e => Assert.Equal("Failed", e.Outcome));
        Assert.Equal("Account.HttpForbidden", failPage1.Value.Entries[0].EventType);
        Assert.Equal("Account.SudoVerificationFailed", failPage1.Value.Entries[1].EventType);

        // FAILURE page 2 (remaining 1 failure -> HasMore = false)
        var failPage2 = await handler.Handle(
            new GetAccountActivityQuery(PageSize: 2, Page: 2, Outcome: "FAILURE"),
            CancellationToken.None
        );
        Assert.True(failPage2.IsSuccess);
        Assert.Equal(3, failPage2.Value.TotalCount);
        Assert.False(failPage2.Value.HasMore);
        Assert.Single(failPage2.Value.Entries);
        Assert.Equal(AuditEventTypes.LoginFailed, failPage2.Value.Entries[0].EventType);
        Assert.Equal("Failed", failPage2.Value.Entries[0].Outcome);

        // SUCCESS page 1 (pageSize 3 of 4 total successes -> HasMore = true)
        var okPage1 = await handler.Handle(
            new GetAccountActivityQuery(PageSize: 3, Page: 1, Outcome: "SUCCESS"),
            CancellationToken.None
        );
        Assert.True(okPage1.IsSuccess);
        Assert.Equal(4, okPage1.Value.TotalCount);
        Assert.True(okPage1.Value.HasMore);
        Assert.Equal(3, okPage1.Value.Entries.Count);
        Assert.All(okPage1.Value.Entries, e => Assert.Equal("Success", e.Outcome));

        // ALL returns all 7 entries
        var allResult = await handler.Handle(
            new GetAccountActivityQuery(PageSize: 50, Page: 1, Outcome: "ALL"),
            CancellationToken.None
        );
        Assert.True(allResult.IsSuccess);
        Assert.Equal(7, allResult.Value.TotalCount);
        Assert.Equal(7, allResult.Value.Entries.Count);

        // Unrecognized outcome fails closed with empty paged result
        var bogus = await handler.Handle(
            new GetAccountActivityQuery(PageSize: 10, Page: 1, Outcome: "UNKNOWN"),
            CancellationToken.None
        );
        Assert.True(bogus.IsSuccess);
        Assert.Equal(0, bogus.Value.TotalCount);
        Assert.Empty(bogus.Value.Entries);
    }
}
