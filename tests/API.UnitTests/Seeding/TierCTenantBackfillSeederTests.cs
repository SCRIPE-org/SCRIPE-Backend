using AstraFlow.Assertions;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Infrastructure.Persistence;
using Compliance.Infrastructure.Persistence.Seeding;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Seeding;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Seeding;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace API.UnitTests.Seeding;

public sealed class TierCTenantBackfillSeederTests
{
    private static readonly DatabaseOptions TestDbOptions = new()
    {
        Mode = "Single",
        Provider = "PostgreSql",
    };

    [Fact]
    public async Task ComplianceTenantBackfillSeeder_BackfillsChildRows_PreservesGlobalDsr_AndIsIdempotent()
    {
        var dbName = $"comp-backfill-{Guid.NewGuid():N}";
        await using var ctx = CreateContext<PostgreSqlComplianceDbContext>(
            opts => new PostgreSqlComplianceDbContext(opts, TestDbOptions),
            dbName
        );

        var tenantId = Guid.NewGuid();
        var regId = Guid.NewGuid();
        var tenantDsrId = Guid.NewGuid();
        var globalDsrId = Guid.NewGuid();

        ctx.RegulationProfiles.Add(
            new RegulationProfile
            {
                Id = regId,
                Code = "GDPR",
                Name = "GDPR",
            }
        );
        ctx.DataSubjectRequests.AddRange(
            new DataSubjectRequest
            {
                Id = tenantDsrId,
                TenantId = tenantId,
                SubjectType = SubjectType.User,
                SubjectId = Guid.NewGuid(),
                SubjectEmail = "tenant@example.test",
                RequestType = DsrRequestType.Export,
                RegulationProfileId = regId,
                Deadline = DateTime.UtcNow.AddDays(30),
            },
            new DataSubjectRequest
            {
                Id = globalDsrId,
                TenantId = null,
                SubjectType = SubjectType.CustomerAccount,
                SubjectId = Guid.NewGuid(),
                SubjectEmail = "global@example.test",
                RequestType = DsrRequestType.Export,
                RegulationProfileId = regId,
                Deadline = DateTime.UtcNow.AddDays(30),
            }
        );
        ctx.DsrStatusHistories.AddRange(
            new DsrStatusHistory
            {
                Id = Guid.NewGuid(),
                DataSubjectRequestId = tenantDsrId,
                TenantId = null,
                FromStatus = DsrStatus.Pending,
                ToStatus = DsrStatus.Processing,
            },
            new DsrStatusHistory
            {
                Id = Guid.NewGuid(),
                DataSubjectRequestId = globalDsrId,
                TenantId = null,
                FromStatus = DsrStatus.Pending,
                ToStatus = DsrStatus.Processing,
            }
        );
        ctx.DsrModuleExecutions.AddRange(
            new DsrModuleExecution
            {
                Id = Guid.NewGuid(),
                DataSubjectRequestId = tenantDsrId,
                TenantId = null,
                ModuleName = "Identity",
            },
            new DsrModuleExecution
            {
                Id = Guid.NewGuid(),
                DataSubjectRequestId = globalDsrId,
                TenantId = null,
                ModuleName = "Identity",
            }
        );
        await ctx.SaveChangesAsync();

        await ComplianceTenantBackfillSeeder.EnsureAsync(ctx, NullLogger.Instance);
        await ComplianceTenantBackfillSeeder.EnsureAsync(ctx, NullLogger.Instance);

        var histories = await ctx.DsrStatusHistories.IgnoreQueryFilters().ToListAsync();
        histories.Single(h => h.DataSubjectRequestId == tenantDsrId).TenantId.Should().Be(tenantId);
        histories.Single(h => h.DataSubjectRequestId == globalDsrId).TenantId.Should().BeNull();

        var executions = await ctx.DsrModuleExecutions.IgnoreQueryFilters().ToListAsync();
        executions
            .Single(e => e.DataSubjectRequestId == tenantDsrId)
            .TenantId.Should()
            .Be(tenantId);
        executions.Single(e => e.DataSubjectRequestId == globalDsrId).TenantId.Should().BeNull();
    }

    [Fact]
    public async Task EntitlementsTenantBackfillSeeder_BackfillsLineItems_IsIdempotent_AndFailsClosedOnOrphans()
    {
        var dbName = $"ent-backfill-{Guid.NewGuid():N}";
        await using var ctx = CreateContext<PostgreSqlEntitlementsDbContext>(
            opts => new PostgreSqlEntitlementsDbContext(opts, TestDbOptions),
            dbName
        );

        var tenantId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var lineId = Guid.NewGuid();

        ctx.Invoices.Add(
            new Invoice
            {
                Id = invoiceId,
                TenantId = tenantId,
                InvoiceNumber = "INV-1",
                Currency = Currency.USD,
                SubTotal = 10m,
                Total = 10m,
            }
        );
        ctx.InvoiceLineItems.Add(
            new InvoiceLineItem
            {
                Id = lineId,
                InvoiceId = invoiceId,
                TenantId = Guid.Empty,
                Description = "Subscription",
                Quantity = 1,
                UnitPrice = 10m,
                Total = 10m,
            }
        );
        await ctx.SaveChangesAsync();

        await EntitlementsTenantBackfillSeeder.EnsureAsync(ctx, NullLogger.Instance);
        await EntitlementsTenantBackfillSeeder.EnsureAsync(ctx, NullLogger.Instance);

        (await ctx.InvoiceLineItems.IgnoreQueryFilters().SingleAsync(l => l.Id == lineId))
            .TenantId.Should()
            .Be(tenantId);

        // Orphan row with Guid.Empty must fail closed
        ctx.InvoiceLineItems.Add(
            new InvoiceLineItem
            {
                Id = Guid.NewGuid(),
                InvoiceId = Guid.NewGuid(),
                TenantId = Guid.Empty,
                Description = "Orphan",
                Quantity = 1,
                UnitPrice = 5m,
                Total = 5m,
            }
        );
        await ctx.SaveChangesAsync();

        var act = () => EntitlementsTenantBackfillSeeder.EnsureAsync(ctx, NullLogger.Instance);
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task IntegrationsTenantBackfillSeeder_BackfillsAllChildTables_PreservesSystemWebhooks_AndFailsClosedOnOrphans()
    {
        var dbName = $"int-backfill-{Guid.NewGuid():N}";
        await using var ctx = CreateContext<PostgreSqlIntegrationsDbContext>(
            opts => new PostgreSqlIntegrationsDbContext(opts, TestDbOptions),
            dbName
        );

        var tenantId = Guid.NewGuid();
        var tenantSubId = Guid.NewGuid();
        var systemSubId = Guid.NewGuid();
        var apiKeyId = Guid.NewGuid();
        var usageId = Guid.NewGuid();
        var scopeChangeId = Guid.NewGuid();
        var dailyStatId = Guid.NewGuid();

        ctx.WebhookSubscriptions.AddRange(
            new WebhookSubscription
            {
                Id = tenantSubId,
                TenantId = tenantId,
                Url = "https://tenant.example.test/wh",
                Secret = "sec-1",
            },
            new WebhookSubscription
            {
                Id = systemSubId,
                TenantId = null,
                Url = "https://sys.example.test/wh",
                Secret = "sec-2",
            }
        );
        ctx.WebhookDeliveryLogs.AddRange(
            new WebhookDeliveryLog
            {
                Id = Guid.NewGuid(),
                SubscriptionId = tenantSubId,
                TenantId = null,
                EventDeliveryId = Guid.NewGuid(),
                EventType = "lead.created",
                PayloadJson = "{}",
                RequestUrl = "https://tenant.example.test/wh",
            },
            new WebhookDeliveryLog
            {
                Id = Guid.NewGuid(),
                SubscriptionId = systemSubId,
                TenantId = null,
                EventDeliveryId = Guid.NewGuid(),
                EventType = "tenant.created",
                PayloadJson = "{}",
                RequestUrl = "https://sys.example.test/wh",
            }
        );
        ctx.ApiKeys.Add(
            new ApiKey
            {
                Id = apiKeyId,
                TenantId = tenantId,
                Name = "Key 1",
                Prefix = "k1",
                KeyHash = "hash1",
                Scopes = "read",
            }
        );
        ctx.ApiKeyUsageLogs.Add(
            new ApiKeyUsageLog
            {
                Id = usageId,
                ApiKeyId = apiKeyId,
                TenantId = Guid.Empty,
                Endpoint = "/api/v1/leads",
                Method = "GET",
            }
        );
        ctx.ApiKeyScopeChangeLogs.Add(
            new ApiKeyScopeChangeLog
            {
                Id = scopeChangeId,
                ApiKeyId = apiKeyId,
                TenantId = Guid.Empty,
                PreviousScopes = "read",
                NewScopes = "read write",
            }
        );
        ctx.ApiKeyDailyStats.Add(
            new ApiKeyDailyStats
            {
                Id = dailyStatId,
                ApiKeyId = apiKeyId,
                TenantId = Guid.Empty,
                Date = DateOnly.FromDateTime(DateTime.UtcNow),
                TotalHits = 10,
            }
        );
        await ctx.SaveChangesAsync();

        await IntegrationsTenantBackfillSeeder.EnsureAsync(ctx, NullLogger.Instance);
        await IntegrationsTenantBackfillSeeder.EnsureAsync(ctx, NullLogger.Instance);

        var logs = await ctx.WebhookDeliveryLogs.IgnoreQueryFilters().ToListAsync();
        logs.Single(l => l.SubscriptionId == tenantSubId).TenantId.Should().Be(tenantId);
        logs.Single(l => l.SubscriptionId == systemSubId).TenantId.Should().BeNull();

        (await ctx.ApiKeyUsageLogs.IgnoreQueryFilters().SingleAsync(x => x.Id == usageId))
            .TenantId.Should()
            .Be(tenantId);
        (
            await ctx
                .ApiKeyScopeChangeLogs.IgnoreQueryFilters()
                .SingleAsync(x => x.Id == scopeChangeId)
        )
            .TenantId.Should()
            .Be(tenantId);
        (await ctx.ApiKeyDailyStats.IgnoreQueryFilters().SingleAsync(x => x.Id == dailyStatId))
            .TenantId.Should()
            .Be(tenantId);

        ctx.ApiKeyUsageLogs.Add(
            new ApiKeyUsageLog
            {
                Id = Guid.NewGuid(),
                ApiKeyId = Guid.NewGuid(),
                TenantId = Guid.Empty,
                Endpoint = "/orphan",
                Method = "GET",
            }
        );
        await ctx.SaveChangesAsync();

        var act = () => IntegrationsTenantBackfillSeeder.EnsureAsync(ctx, NullLogger.Instance);
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task IdentityTenantBackfillSeeder_BackfillsUserAndUserChildren_PreservesPlatformUser_AndIsIdempotent()
    {
        var dbName = $"id-backfill-{Guid.NewGuid():N}";
        await using var ctx = CreateContext<PostgreSqlIdentityDbContext>(
            opts => new PostgreSqlIdentityDbContext(opts, TestDbOptions),
            dbName
        );

        var tenantId = Guid.NewGuid();
        var tenantUserId = Guid.NewGuid();
        var platformUserId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        ctx.Users.AddRange(
            new global::Identity.Domain.Entities.User
            {
                Id = tenantUserId,
                TenantId = tenantId,
                Username = "tenant-adm",
                Email = "ta@example.test",
                PasswordHash = "hash",
            },
            new global::Identity.Domain.Entities.User
            {
                Id = platformUserId,
                TenantId = null,
                Username = "plat-adm",
                Email = "pa@example.test",
                PasswordHash = "hash",
            }
        );
        ctx.CustomerAccounts.Add(
            new CustomerAccount
            {
                Id = userId,
                TenantId = tenantId,
                Username = "usr-1",
                Email = "usr@example.test",
                PasswordHash = "hash",
            }
        );

        var sgTenantId = Guid.NewGuid();
        var sgPlatId = Guid.NewGuid();
        var pkTenantId = Guid.NewGuid();
        var pkPlatId = Guid.NewGuid();
        var rtUserId = Guid.NewGuid();
        var rtCustomerAccountId = Guid.NewGuid();
        var rtPlatId = Guid.NewGuid();
        var otpUserId = Guid.NewGuid();
        var otpCustomerAccountId = Guid.NewGuid();
        var devUserId = Guid.NewGuid();
        var devCustomerAccountId = Guid.NewGuid();
        var devPlatId = Guid.NewGuid();

        ctx.ScopeGrants.AddRange(
            new ScopeGrant
            {
                Id = sgTenantId,
                UserId = tenantUserId,
                TenantId = null,
                Scope = "academy:view",
            },
            new ScopeGrant
            {
                Id = sgPlatId,
                UserId = platformUserId,
                TenantId = null,
                Scope = "platform:view",
            }
        );
        ctx.UserPasskeys.AddRange(
            new UserPasskey
            {
                Id = pkTenantId,
                UserId = tenantUserId,
                TenantId = null,
                CredentialId = "c1",
                PublicKey = "p1",
            },
            new UserPasskey
            {
                Id = pkPlatId,
                UserId = platformUserId,
                TenantId = null,
                CredentialId = "c2",
                PublicKey = "p2",
            }
        );
        ctx.RefreshTokens.AddRange(
            new RefreshToken
            {
                Id = rtUserId,
                UserId = tenantUserId,
                TenantId = null,
                Token = "tok1",
                ExpiresAt = DateTime.UtcNow.AddDays(1),
            },
            new RefreshToken
            {
                Id = rtCustomerAccountId,
                CustomerAccountId = userId,
                TenantId = null,
                Token = "tok2",
                ExpiresAt = DateTime.UtcNow.AddDays(1),
            },
            new RefreshToken
            {
                Id = rtPlatId,
                UserId = platformUserId,
                TenantId = null,
                Token = "tok3",
                ExpiresAt = DateTime.UtcNow.AddDays(1),
            }
        );
        ctx.OtpCodes.AddRange(
            new OtpCode
            {
                Id = otpUserId,
                UserId = tenantUserId,
                TenantId = null,
                Code = "123456",
                Email = "ta@example.test",
                ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            },
            new OtpCode
            {
                Id = otpCustomerAccountId,
                CustomerAccountId = userId,
                TenantId = null,
                Code = "654321",
                Email = "usr@example.test",
                ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            }
        );
        ctx.DeviceRegistrations.AddRange(
            new DeviceRegistration
            {
                Id = devUserId,
                UserId = tenantUserId,
                TenantId = null,
                DeviceIdentifier = "d1",
            },
            new DeviceRegistration
            {
                Id = devCustomerAccountId,
                CustomerAccountId = userId,
                TenantId = null,
                DeviceIdentifier = "d2",
            },
            new DeviceRegistration
            {
                Id = devPlatId,
                UserId = platformUserId,
                TenantId = null,
                DeviceIdentifier = "d3",
            }
        );
        await ctx.SaveChangesAsync();

        await IdentityTenantBackfillSeeder.EnsureAsync(ctx, NullLogger.Instance);
        await IdentityTenantBackfillSeeder.EnsureAsync(ctx, NullLogger.Instance);

        (await ctx.ScopeGrants.IgnoreQueryFilters().SingleAsync(x => x.Id == sgTenantId))
            .TenantId.Should()
            .Be(tenantId);
        (await ctx.ScopeGrants.IgnoreQueryFilters().SingleAsync(x => x.Id == sgPlatId))
            .TenantId.Should()
            .BeNull();

        (await ctx.UserPasskeys.IgnoreQueryFilters().SingleAsync(x => x.Id == pkTenantId))
            .TenantId.Should()
            .Be(tenantId);
        (await ctx.UserPasskeys.IgnoreQueryFilters().SingleAsync(x => x.Id == pkPlatId))
            .TenantId.Should()
            .BeNull();

        (await ctx.RefreshTokens.IgnoreQueryFilters().SingleAsync(x => x.Id == rtUserId))
            .TenantId.Should()
            .Be(tenantId);
        (await ctx.RefreshTokens.IgnoreQueryFilters().SingleAsync(x => x.Id == rtCustomerAccountId))
            .TenantId.Should()
            .Be(tenantId);
        (await ctx.RefreshTokens.IgnoreQueryFilters().SingleAsync(x => x.Id == rtPlatId))
            .TenantId.Should()
            .BeNull();

        (await ctx.OtpCodes.IgnoreQueryFilters().SingleAsync(x => x.Id == otpUserId))
            .TenantId.Should()
            .Be(tenantId);
        (await ctx.OtpCodes.IgnoreQueryFilters().SingleAsync(x => x.Id == otpCustomerAccountId))
            .TenantId.Should()
            .Be(tenantId);

        (await ctx.DeviceRegistrations.IgnoreQueryFilters().SingleAsync(x => x.Id == devUserId))
            .TenantId.Should()
            .Be(tenantId);
        (await ctx.DeviceRegistrations.IgnoreQueryFilters().SingleAsync(x => x.Id == devCustomerAccountId))
            .TenantId.Should()
            .Be(tenantId);
        (await ctx.DeviceRegistrations.IgnoreQueryFilters().SingleAsync(x => x.Id == devPlatId))
            .TenantId.Should()
            .BeNull();
    }

    private static TContext CreateContext<TContext>(
        Func<DbContextOptions<TContext>, TContext> factory,
        string dbName
    )
        where TContext : DbContext
    {
        var opts = new DbContextOptionsBuilder<TContext>().UseInMemoryDatabase(dbName).Options;
        return factory(opts);
    }
}
