using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;
using Identity.Application.Queries.Account;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Unit tests verifying real server rate-limit configuration and database audit/PAT usage telemetry
/// in <see cref="GetAccountIntegrationsQueryHandler"/>.
/// </summary>
public sealed class AccountIntegrationsTelemetryTests
{
    private readonly SovereignAccountTestContext _ctx = new();
    private readonly ISovereignAccountRepository _sovereignRepo =
        Substitute.For<ISovereignAccountRepository>();
    private readonly IAuditLogRepository _auditLogRepo = Substitute.For<IAuditLogRepository>();

    [Fact]
    public async Task Handle_WhenRateLimitingEnabled_ComputesRealHourlyRemainingPercentageAndPatMetrics()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        var now = DateTime.UtcNow;

        var usedPatId = Guid.NewGuid();
        var unusedPatId = Guid.NewGuid();
        var pats = new List<PersonalAccessToken>
        {
            new()
            {
                Id = usedPatId,
                AdminId = adminId,
                TenantId = tenantId,
                Name = "CI/CD Exporter",
                TokenPrefix = "scr_pat_ci",
                TokenHash = "hash_ci",
                ScopesJson = "[\"crm.leads.view\"]",
                AllowedCidrsJson = "[\"10.0.0.0/8\"]",
                ExpiresAtUtc = now.AddDays(30),
                LastUsedAtUtc = now.AddMinutes(-15),
                LastUsedIp = "10.0.0.5",
                CreatedAt = now.AddDays(-5),
            },
            new()
            {
                Id = unusedPatId,
                AdminId = adminId,
                TenantId = tenantId,
                Name = "Idle Reporting CLI",
                TokenPrefix = "scr_pat_idle",
                TokenHash = "hash_idle",
                ScopesJson = "[\"crm.leads.view\"]",
                AllowedCidrsJson = "[]",
                ExpiresAtUtc = now.AddDays(30),
                LastUsedAtUtc = null,
                CreatedAt = now.AddDays(-10),
            },
        };

        _sovereignRepo
            .GetIdentityProvidersWithLinksAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns([]);
        _sovereignRepo
            .GetPersonalAccessTokensAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(pats);

        var auditItems = new List<AuditLog>
        {
            new()
            {
                Id = Guid.NewGuid(),
                UserId = adminId,
                EventType = "Account.PersonalAccessTokenCreated",
                Metadata = $"{{\"PatId\":\"{usedPatId}\"}}",
                Timestamp = now.AddMinutes(-20),
            },
            new()
            {
                Id = Guid.NewGuid(),
                UserId = adminId,
                EventType = "Account.PersonalAccessTokenRolled",
                Metadata = $"{{\"PatId\":\"{usedPatId}\"}}",
                Timestamp = now.AddMinutes(-45),
            },
            new()
            {
                Id = Guid.NewGuid(),
                UserId = adminId,
                EventType = "Login",
                Timestamp = now.AddHours(-6),
            },
        };

        _auditLogRepo
            .GetSecurityEventsForUserPagedAsync(
                adminId,
                1,
                100,
                null,
                "All",
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PagedResult<AuditLog>(auditItems, totalCount: 3, pageNumber: 1, pageSize: 100)
            );

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimiting:Enabled"] = "true",
                    ["RateLimiting:PerUserLimit"] = "10", // 600 req/hr
                }
            )
            .Build();

        var handler = new GetAccountIntegrationsQueryHandler(
            _ctx.CurrentUser,
            _sovereignRepo,
            _ctx.IdEncryption,
            _ctx.Localizer,
            auditLogRepository: _auditLogRepo,
            configuration: config
        );

        var result = await handler.Handle(
            new GetAccountIntegrationsQuery(),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        var telemetry = result.Value.RateLimitTelemetry;
        Assert.NotNull(telemetry);
        Assert.True(telemetry!.RateLimitingEnabled);
        Assert.Equal(10, telemetry.RequestsPerMinuteLimit);
        Assert.Equal(10, telemetry.ConfiguredRequestsPerMinuteLimit);
        Assert.Equal(600, telemetry.HourlyLimit);
        Assert.Equal(2, telemetry.HourlyRequestsUsed);
        Assert.Equal(598, telemetry.HourlyRemaining);
        Assert.Equal(3, telemetry.DailyRequestsUsed);
        Assert.Equal(99.7, telemetry.RemainingQuotaPercentage);

        var usedPatDto = result.Value.PersonalAccessTokens[0];
        var unusedPatDto = result.Value.PersonalAccessTokens[1];
        Assert.Equal(10, usedPatDto.RateLimitPerMinute);
        Assert.Equal(2, usedPatDto.DailyRequestCount);
        Assert.Equal(10, unusedPatDto.RateLimitPerMinute);
        Assert.Equal(0, unusedPatDto.DailyRequestCount);
    }

    [Fact]
    public async Task Handle_WhenRateLimitingDisabledInDev_ReportsUnthrottledStateWithRealAuditUsage()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        var now = DateTime.UtcNow;

        var patId = Guid.NewGuid();
        _sovereignRepo
            .GetIdentityProvidersWithLinksAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns([]);
        _sovereignRepo
            .GetPersonalAccessTokensAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([
                new PersonalAccessToken
                {
                    Id = patId,
                    AdminId = adminId,
                    TenantId = tenantId,
                    Name = "Dev Sync Token",
                    TokenPrefix = "scr_pat_dev",
                    TokenHash = "hash_dev",
                    ScopesJson = "[\"admins.view\"]",
                    ExpiresAtUtc = now.AddDays(30),
                    CreatedAt = now.AddDays(-1),
                },
            ]);

        _auditLogRepo
            .GetSecurityEventsForUserPagedAsync(
                adminId,
                1,
                100,
                null,
                "All",
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PagedResult<AuditLog>(
                    [
                        new AuditLog
                        {
                            Id = Guid.NewGuid(),
                            UserId = adminId,
                            EventType = "Account.PersonalAccessTokenCreated",
                            Metadata = $"{{\"PatId\":\"{patId}\"}}",
                            Timestamp = now.AddMinutes(-5),
                        },
                    ],
                    totalCount: 1,
                    pageNumber: 1,
                    pageSize: 100
                )
            );

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimiting:Enabled"] = "false",
                    ["RateLimiting:PerUserLimit"] = "100",
                }
            )
            .Build();

        var handler = new GetAccountIntegrationsQueryHandler(
            _ctx.CurrentUser,
            _sovereignRepo,
            _ctx.IdEncryption,
            _ctx.Localizer,
            auditLogRepository: _auditLogRepo,
            configuration: config
        );

        var result = await handler.Handle(
            new GetAccountIntegrationsQuery(),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        var telemetry = result.Value.RateLimitTelemetry!;
        Assert.False(telemetry.RateLimitingEnabled);
        Assert.Null(telemetry.RequestsPerMinuteLimit);
        Assert.Equal(100, telemetry.ConfiguredRequestsPerMinuteLimit);
        Assert.Null(telemetry.HourlyLimit);
        Assert.Equal(1, telemetry.HourlyRequestsUsed);
        Assert.Null(telemetry.HourlyRemaining);
        Assert.Equal(1, telemetry.DailyRequestsUsed);
        Assert.Null(telemetry.RemainingQuotaPercentage);

        Assert.Null(result.Value.PersonalAccessTokens[0].RateLimitPerMinute);
        Assert.Equal(1, result.Value.PersonalAccessTokens[0].DailyRequestCount);
    }

    [Fact]
    public async Task Handle_WhenHourlyUsageExceedsLimit_ClampsRemainingAndPercentageAtZero()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        var now = DateTime.UtcNow;

        _sovereignRepo
            .GetIdentityProvidersWithLinksAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns([]);
        _sovereignRepo
            .GetPersonalAccessTokensAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([]);

        var items = new List<AuditLog>
        {
            new()
            {
                Id = Guid.NewGuid(),
                UserId = adminId,
                EventType = "Login",
                Timestamp = now.AddMinutes(-2),
            },
        };

        _auditLogRepo
            .GetSecurityEventsForUserPagedAsync(
                adminId,
                1,
                100,
                null,
                "All",
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PagedResult<AuditLog>(items, totalCount: 150, pageNumber: 1, pageSize: 100)
            );

        _auditLogRepo
            .GetSecurityEventsForUserPagedAsync(
                adminId,
                1,
                1,
                null,
                "All",
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new PagedResult<AuditLog>(items, totalCount: 75, pageNumber: 1, pageSize: 1));

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimiting:Enabled"] = "true",
                    ["RateLimiting:PerUserLimit"] = "1", // 60 req/hr < 75 used
                }
            )
            .Build();

        var handler = new GetAccountIntegrationsQueryHandler(
            _ctx.CurrentUser,
            _sovereignRepo,
            _ctx.IdEncryption,
            _ctx.Localizer,
            auditLogRepository: _auditLogRepo,
            configuration: config
        );

        var result = await handler.Handle(
            new GetAccountIntegrationsQuery(),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        var telemetry = result.Value.RateLimitTelemetry!;
        Assert.Equal(60, telemetry.HourlyLimit);
        Assert.Equal(75, telemetry.HourlyRequestsUsed);
        Assert.Equal(0, telemetry.HourlyRemaining);
        Assert.Equal(150, telemetry.DailyRequestsUsed);
        Assert.Equal(0.0, telemetry.RemainingQuotaPercentage);
    }
}
