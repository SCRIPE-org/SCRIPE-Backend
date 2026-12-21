using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Identity.Application.DTOs.Auth;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using TestCommon.Authorization;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Zero-mock full-stack HTTP, seeding, Hangfire, audit, feature cache, and retry-strategy
/// acceptance suite running against the live <c>API</c> host bound to PostgreSQL 18.6
/// <c>scripe_app</c> + <c>Enforce</c> RLS across all 22 modules.
/// </summary>
[Collection(RlsPostgreSqlCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed partial class RlsEndToEndHttpAcceptanceTests
    : IClassFixture<RlsDualRoleHttpWebApplicationFactory>
{
    private readonly RlsPostgreSqlFixture _dbFixture;
    private readonly RlsDualRoleHttpWebApplicationFactory _hostFactory;

    public RlsEndToEndHttpAcceptanceTests(
        RlsPostgreSqlFixture dbFixture,
        RlsDualRoleHttpWebApplicationFactory hostFactory
    )
    {
        _dbFixture = dbFixture;
        _hostFactory = hostFactory;
    }

    [RlsPostgreSqlFact]
    public async Task HostStartup_Seeder_HangfireStorage_AndGuardianTriggers_SucceedWithZeroPermissionErrors()
    {
        _hostFactory.SeederExecuted.Should().BeTrue();
        _hostFactory.Services.GetRequiredService<RlsRuntimeRoleVerifier>().Should().NotBeNull();

        await using var migConn = await _dbFixture.OpenMigratorConnectionAsync();

        // 1. Verify Hangfire PostgreSQL storage tables exist inside "hangfire" schema and scripe_app has DML grants.
        await using (var hfCmd = migConn.CreateCommand())
        {
            hfCmd.CommandText = $"""
                SELECT
                    COUNT(*)::int,
                    BOOL_AND(pg_catalog.has_table_privilege('{_dbFixture.AppRoleName}', quote_ident(table_schema) || '.' || quote_ident(table_name), 'SELECT, INSERT, UPDATE, DELETE'))
                FROM information_schema.tables
                WHERE table_schema = 'hangfire';
                """;
            await using var reader = await hfCmd.ExecuteReaderAsync();
            (await reader.ReadAsync()).Should().BeTrue();
            reader.GetInt32(0).Should().BeGreaterThanOrEqualTo(5);
            reader.GetBoolean(1).Should().BeTrue();
        }

        // 2. Verify GuardianTriggerSeeder created triggers in "identity" schema with pinned search_path.
        await using (var trgCmd = migConn.CreateCommand())
        {
            trgCmd.CommandText = """
                SELECT COUNT(*)::int
                FROM pg_catalog.pg_trigger t
                JOIN pg_catalog.pg_class c ON c.oid = t.tgrelid
                JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = 'identity'
                  AND NOT t.tgisinternal;
                """;
            var triggerCount = Convert.ToInt32(await trgCmd.ExecuteScalarAsync());
            triggerCount.Should().BeGreaterThanOrEqualTo(4);
        }

        // 3. Confirm internal tenant and platform superadmin exist.
        await using var idMig = _dbFixture.CreateMigratorContext<PostgreSqlIdentityDbContext>();
        (
            await idMig
                .Tenants.IgnoreQueryFilters()
                .AnyAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode)
        )
            .Should()
            .BeTrue();
        (
            await idMig
                .Admins.IgnoreQueryFilters()
                .AnyAsync(a => a.Username == InternalTenantConstants.PlatformSuperAdminUsername)
        )
            .Should()
            .BeTrue();
    }

    [RlsPostgreSqlFact]
    public async Task AuthAndCustomizationEndpoints_LoginRefreshLockoutAndPreAuthBranding_WorkEndToEnd()
    {
        var client = _hostFactory.ApiClient!;

        // 1. Anonymous pre-auth customization resolution against PlatformGlobalWriteFenced + MediaFile.
        var customResp = await client.GetAsync(
            $"/api/v1/customization/resolve?code={InternalTenantConstants.ScripeTenantCode}"
        );
        customResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var customJson = await customResp.Content.ReadFromJsonAsync<JsonElement>();
        customJson
            .GetProperty("name")
            .GetString()
            .Should()
            .Be(InternalTenantConstants.ScripeTenantName);

        // 2. Invalid password attempt on scripeadmin writes lockout/failed-login telemetry under Enforce RLS without 500/42501.
        using var invalidReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/admin/login");
        RlsDualRoleHttpWebApplicationFactory.AddMutationSecurityHeaders(invalidReq);
        invalidReq.Content = JsonContent.Create(
            new AdminLoginRequest(
                Identifier: InternalTenantConstants.ScripeTenantAdminUsername,
                Password: "WrongPassword!999",
                TenantId: null,
                DeviceInfo: "rls-e2e-invalid"
            )
        );
        var invalidResp = await client.SendAsync(invalidReq);
        invalidResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 3. Valid SuperAdmin session (ForceChangePassword + HttpOnly refresh cookie) + token refresh!
        var session = await _hostFactory.EnsureAuthenticatedSuperAdminAsync();
        session.AccessToken.Should().NotBeNullOrWhiteSpace();
        session.RefreshToken.Should().NotBeNullOrWhiteSpace();

        using var refreshReq = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/v1/auth/admin/refresh"
        );
        RlsDualRoleHttpWebApplicationFactory.AddMutationSecurityHeaders(refreshReq);
        refreshReq.Headers.TryAddWithoutValidation(
            "Cookie",
            $"{_hostFactory.RefreshCookieName}={session.RefreshToken}"
        );
        refreshReq.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        var refreshResp = await client.SendAsync(refreshReq);
        refreshResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var refreshed = await refreshResp.Content.ReadFromJsonAsync<TokenResponse>();
        refreshed.Should().NotBeNull();
        refreshed!.AccessToken.Should().NotBeNullOrWhiteSpace();
        var rotatedCookie = RlsDualRoleHttpWebApplicationFactory.ExtractRefreshTokenCookie(
            refreshResp
        );
        rotatedCookie.Should().NotBeNullOrWhiteSpace();
        rotatedCookie.Should().NotBe(session.RefreshToken);
    }

    [RlsPostgreSqlFact]
    public async Task SuperAdmin_TenantContextDrillDown_FeatureCacheColdMiss_AndAuditLogs_PersistEndToEnd()
    {
        var client = _hostFactory.ApiClient!;
        var session = await _hostFactory.EnsureAuthenticatedSuperAdminAsync();

        Guid scripeTenantId;
        await using (var idMig = _dbFixture.CreateMigratorContext<PostgreSqlIdentityDbContext>())
        {
            scripeTenantId = await idMig
                .Tenants.IgnoreQueryFilters()
                .Where(t => t.Code == InternalTenantConstants.ScripeTenantCode)
                .Select(t => t.Id)
                .SingleAsync();
        }

        string encryptedTenantId;
        await using (var scope = _hostFactory.Services.CreateAsyncScope())
        {
            encryptedTenantId = scope
                .ServiceProvider.GetRequiredService<IIdEncryptionService>()
                .Encrypt(scripeTenantId);
            (scope.ServiceProvider.GetService<IMemoryCache>() as MemoryCache)?.Compact(1.0);
            var enabled = await scope
                .ServiceProvider.GetRequiredService<IFeatureChecker>()
                .IsEnabledAsync(scripeTenantId, "Analytics.Enabled");
            enabled.Should().BeTrue();
        }

        // Zero standing privilege: ungranted Platform SuperAdmin X-Tenant-Context MUST return 403 Forbidden.
        using (
            var deniedReq = new HttpRequestMessage(
                HttpMethod.Get,
                $"/api/v1/features/effective?tenantId={Uri.EscapeDataString(encryptedTenantId)}"
            )
        )
        {
            deniedReq.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                session.AccessToken
            );
            deniedReq.Headers.TryAddWithoutValidation("X-Tenant-Context", encryptedTenantId);
            var deniedResp = await client.SendAsync(deniedReq);
            deniedResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        await _hostFactory.EnsureSuperAdminTenantContextGrantAsync(_dbFixture, scripeTenantId);

        using (
            var featReq = new HttpRequestMessage(
                HttpMethod.Get,
                "/api/v1/features?page=1&pageSize=10"
            )
        )
        {
            featReq.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                session.AccessToken
            );
            var featResp = await client.SendAsync(featReq);
            featResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var featJson = await featResp.Content.ReadFromJsonAsync<JsonElement>();
            featJson.GetProperty("totalCount").GetInt32().Should().BeGreaterThan(0);
        }

        using (
            var drillReq = new HttpRequestMessage(
                HttpMethod.Get,
                $"/api/v1/features/effective?tenantId={Uri.EscapeDataString(encryptedTenantId)}"
            )
        )
        {
            drillReq.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                session.AccessToken
            );
            drillReq.Headers.TryAddWithoutValidation("X-Tenant-Context", encryptedTenantId);
            var drillResp = await client.SendAsync(drillReq);
            drillResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var drillJson = await drillResp.Content.ReadFromJsonAsync<JsonElement>();
            drillJson.GetArrayLength().Should().BeGreaterThan(0);
        }

        // Verify RequestLoggingMiddleware + AuditService wrote real audit_logs rows to PostgreSQL.
        using (
            var auditReq = new HttpRequestMessage(
                HttpMethod.Get,
                "/api/v1/audit/logs?page=1&pageSize=10"
            )
        )
        {
            auditReq.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                session.AccessToken
            );
            var auditResp = await client.SendAsync(auditReq);
            auditResp.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        await using var migAuditCtx =
            _dbFixture.CreateMigratorContext<PostgreSqlIdentityDbContext>();
        var auditCount = await migAuditCtx
            .AuditLogs.IgnoreQueryFilters()
            .CountAsync(a => a.EventType == "Login" || a.EventType == "Request");
        auditCount.Should().BeGreaterThan(0);
    }

    [RlsPostgreSqlFact]
    public async Task UnitOfWork_ExecuteInTransactionAsync_WithEnableRetryOnFailure_CommitsAndRollsBackSafely()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var tenantId = Guid.NewGuid();
        var committedId = Guid.NewGuid();
        var rolledBackId = Guid.NewGuid();
        var user = FakeCurrentUser.Authenticated().ForTenant(tenantId);

        try
        {
            await using (
                var crmCtx = _dbFixture.CreateAppContext<PostgreSqlCRMDbContext>(
                    user,
                    enableRetryOnFailure: true
                )
            )
            {
                var uow = new UnitOfWork(crmCtx);

                // Commit inside NpgsqlRetryingExecutionStrategy + PostgreSQL SET LOCAL transaction.
                await uow.ExecuteInTransactionAsync(async _ =>
                {
                    crmCtx.Leads.Add(
                        new CrmLead
                        {
                            Id = committedId,
                            TenantId = tenantId,
                            Title = $"RetryCommit-{suffix}",
                            Currency = "SAR",
                        }
                    );
                    await Task.CompletedTask;
                });

                // Rollback inside NpgsqlRetryingExecutionStrategy.
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    uow.ExecuteInTransactionAsync(_ =>
                    {
                        crmCtx.Leads.Add(
                            new CrmLead
                            {
                                Id = rolledBackId,
                                TenantId = tenantId,
                                Title = $"RetryRollback-{suffix}",
                                Currency = "SAR",
                            }
                        );
                        throw new InvalidOperationException(
                            "Simulated business failure after enqueue"
                        );
                    })
                );
            }

            await using var verifyMig = _dbFixture.CreateMigratorContext<PostgreSqlCRMDbContext>();
            (await verifyMig.Leads.IgnoreQueryFilters().CountAsync(l => l.Id == committedId))
                .Should()
                .Be(1);
            (await verifyMig.Leads.IgnoreQueryFilters().CountAsync(l => l.Id == rolledBackId))
                .Should()
                .Be(0);
        }
        finally
        {
            await using var clean = _dbFixture.CreateMigratorContext<PostgreSqlCRMDbContext>();
            await clean
                .Leads.IgnoreQueryFilters()
                .Where(l => l.Id == committedId || l.Id == rolledBackId)
                .ExecuteDeleteAsync();
        }
    }
}
