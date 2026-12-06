using AstraFlow.Assertions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.RowLevelSecurity;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OpenIddict.EntityFrameworkCore.Models;
using TestCommon.Authorization;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Live PostgreSQL 18.6 adversarial proofs for the three non-tenant security tiers:
/// <see cref="RlsTableTier.PlatformOnly"/>, <see cref="RlsTableTier.OutboxWriteAppend"/>,
/// and <see cref="RlsTableTier.PlatformGlobalWriteFenced"/>.
/// </summary>
[Collection(RlsPostgreSqlCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed class RlsPlatformAndOutboxTierTests
{
    private readonly RlsPostgreSqlFixture _fixture;

    public RlsPlatformAndOutboxTierTests(RlsPostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [RlsPostgreSqlFact]
    public async Task PlatformOnlyTables_BlockTenantReadAndWrite_AllowPlatformAndPreAuthLookup()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var tenantA = Guid.NewGuid();
        var pendingId = Guid.NewGuid();
        var inboxEventId = Guid.NewGuid();
        var appId = $"rls-oid-{suffix}";

        await using (var entMig = _fixture.CreateMigratorContext<PostgreSqlEntitlementsDbContext>())
        {
            entMig.PendingSignupSessions.Add(
                new PendingSignupSession
                {
                    Id = pendingId,
                    SessionId = $"cs_test_{suffix}",
                    PaymentGateway = "Stripe",
                    EditionId = "sports-enterprise",
                    BillingCycle = "Monthly",
                    Currency = "USD",
                    ContactEmail = $"signup-{suffix}@example.test",
                    Status = "Pending",
                    ExpiresAt = DateTime.UtcNow.AddHours(1),
                }
            );
            await entMig.SaveChangesAsync();
        }

        await using (var idMig = _fixture.CreateMigratorContext<PostgreSqlIdentityDbContext>())
        {
            idMig.InboxMessages.Add(
                new InboxMessage
                {
                    EventId = inboxEventId,
                    HandlerName = $"Handler-{suffix}",
                    ProcessedOn = DateTime.UtcNow,
                }
            );
            idMig
                .Set<OpenIddictEntityFrameworkCoreApplication>()
                .Add(
                    new OpenIddictEntityFrameworkCoreApplication
                    {
                        Id = appId,
                        ClientId = $"client-{suffix}",
                        DisplayName = $"OAuthApp-{suffix}",
                        ClientType = "confidential",
                    }
                );
            await idMig.SaveChangesAsync();
        }

        try
        {
            var tenantUser = FakeCurrentUser.Authenticated().ForTenant(tenantA);

            await using (
                var entApp = _fixture.CreateAppContext<PostgreSqlEntitlementsDbContext>(
                    tenantUser,
                    includeWriteGuard: false
                )
            )
            {
                (
                    await entApp
                        .PendingSignupSessions.IgnoreQueryFilters()
                        .CountAsync(p => p.Id == pendingId)
                )
                    .Should()
                    .Be(0);
                (
                    await entApp
                        .PendingSignupSessions.IgnoreQueryFilters()
                        .Where(p => p.Id == pendingId)
                        .ExecuteDeleteAsync()
                )
                    .Should()
                    .Be(0);

                entApp.PendingSignupSessions.Add(
                    new PendingSignupSession
                    {
                        Id = Guid.NewGuid(),
                        SessionId = $"cs_forged_{suffix}",
                        EditionId = "e",
                        BillingCycle = "Monthly",
                        ContactEmail = "f@example.test",
                        ExpiresAt = DateTime.UtcNow.AddHours(1),
                    }
                );
                var dbEx = await Assert.ThrowsAsync<DbUpdateException>(() =>
                    entApp.SaveChangesAsync()
                );
                Assert.IsType<PostgresException>(dbEx.InnerException).SqlState.Should().Be("42501");
            }

            await using (
                var idApp = _fixture.CreateAppContext<PostgreSqlIdentityDbContext>(
                    tenantUser,
                    includeWriteGuard: false
                )
            )
            {
                (
                    await idApp
                        .InboxMessages.IgnoreQueryFilters()
                        .CountAsync(i => i.EventId == inboxEventId)
                )
                    .Should()
                    .Be(0);
                (
                    await idApp
                        .Set<OpenIddictEntityFrameworkCoreApplication>()
                        .IgnoreQueryFilters()
                        .CountAsync(a => a.Id == appId)
                )
                    .Should()
                    .Be(0);

                idApp.InboxMessages.Add(
                    new InboxMessage
                    {
                        EventId = Guid.NewGuid(),
                        HandlerName = $"Forged-{suffix}",
                        ProcessedOn = DateTime.UtcNow,
                    }
                );
                var inboxEx = await Assert.ThrowsAsync<DbUpdateException>(() =>
                    idApp.SaveChangesAsync()
                );
                Assert
                    .IsType<PostgresException>(inboxEx.InnerException)
                    .SqlState.Should()
                    .Be("42501");
            }

            // PreAuthLookup elevation explicitly unlocks PlatformOnly reads while active.
            var anonUser = FakeCurrentUser.Anonymous();
            await using (
                var preAuthCtx = _fixture.CreateAppContext<PostgreSqlEntitlementsDbContext>(
                    anonUser
                )
            )
            using (
                RlsElevationScope.BeginAmbient(
                    RlsElevationReason.PreAuthLookup,
                    "Verify pending signup lookup"
                )
            )
            {
                (
                    await preAuthCtx
                        .PendingSignupSessions.IgnoreQueryFilters()
                        .CountAsync(p => p.Id == pendingId)
                )
                    .Should()
                    .Be(1);
            }
        }
        finally
        {
            await using var entClean =
                _fixture.CreateMigratorContext<PostgreSqlEntitlementsDbContext>();
            await entClean
                .PendingSignupSessions.IgnoreQueryFilters()
                .Where(p => p.Id == pendingId)
                .ExecuteDeleteAsync();

            await using var idClean = _fixture.CreateMigratorContext<PostgreSqlIdentityDbContext>();
            await idClean
                .InboxMessages.IgnoreQueryFilters()
                .Where(i => i.EventId == inboxEventId)
                .ExecuteDeleteAsync();
            await idClean
                .Set<OpenIddictEntityFrameworkCoreApplication>()
                .IgnoreQueryFilters()
                .Where(a => a.Id == appId)
                .ExecuteDeleteAsync();
        }
    }

    [RlsPostgreSqlFact]
    public async Task OutboxWriteAppend_AllowsTenantInsert_BlocksTenantSelectUpdateDeleteAndAnonymousInsert()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var tenantA = Guid.NewGuid();
        var msgId = Guid.NewGuid();

        try
        {
            var tenantUser = FakeCurrentUser.Authenticated().ForTenant(tenantA);

            // 1. Authenticated tenant commits domain transaction -> Outbox INSERT succeeds, SELECT returns 0!
            await using (
                var idTenant = _fixture.CreateAppContext<PostgreSqlIdentityDbContext>(
                    tenantUser,
                    includeWriteGuard: false
                )
            )
            {
                idTenant.OutboxMessages.Add(
                    new OutboxMessage
                    {
                        Id = msgId,
                        Type = "Identity.Tests.SampleEvent",
                        Content = $"{{\"suffix\":\"{suffix}\"}}",
                        OccurredOn = DateTime.UtcNow,
                    }
                );
                await idTenant.SaveChangesAsync();

                (await idTenant.OutboxMessages.IgnoreQueryFilters().CountAsync(m => m.Id == msgId))
                    .Should()
                    .Be(0);
                (
                    await idTenant
                        .OutboxMessages.IgnoreQueryFilters()
                        .Where(m => m.Id == msgId)
                        .ExecuteUpdateAsync(s => s.SetProperty(m => m.Error, "TAMPERED"))
                )
                    .Should()
                    .Be(0);
                (
                    await idTenant
                        .OutboxMessages.IgnoreQueryFilters()
                        .Where(m => m.Id == msgId)
                        .ExecuteDeleteAsync()
                )
                    .Should()
                    .Be(0);
            }

            // 2. Unset/anonymous caller cannot append to OutboxMessages (42501).
            var anonUser = FakeCurrentUser.Anonymous();
            await using (
                var idAnon = _fixture.CreateAppContext<PostgreSqlIdentityDbContext>(
                    anonUser,
                    includeWriteGuard: false
                )
            )
            {
                idAnon.OutboxMessages.Add(
                    new OutboxMessage
                    {
                        Id = Guid.NewGuid(),
                        Type = "Identity.Tests.Anon",
                        Content = "{}",
                        OccurredOn = DateTime.UtcNow,
                    }
                );
                var ex = await Assert.ThrowsAsync<DbUpdateException>(() =>
                    idAnon.SaveChangesAsync()
                );
                Assert.IsType<PostgresException>(ex.InnerException).SqlState.Should().Be("42501");
            }

            // 3. Background worker under BackgroundJob elevation reads and marks ProcessedOn.
            var workerUser = FakeCurrentUser.Anonymous();
            await using (
                var workerCtx = _fixture.CreateAppContext<PostgreSqlIdentityDbContext>(
                    workerUser,
                    includeWriteGuard: false
                )
            )
            using (
                RlsElevationScope.BeginAmbient(
                    RlsElevationReason.BackgroundJob,
                    "Process outbox row"
                )
            )
            {
                var found = await workerCtx
                    .OutboxMessages.IgnoreQueryFilters()
                    .SingleOrDefaultAsync(m => m.Id == msgId);
                found.Should().NotBeNull();
                found!.Error.Should().BeNull();
                found.ProcessedOn = DateTime.UtcNow;
                await workerCtx.SaveChangesAsync();
            }
        }
        finally
        {
            await using var idClean = _fixture.CreateMigratorContext<PostgreSqlIdentityDbContext>();
            await idClean
                .OutboxMessages.IgnoreQueryFilters()
                .Where(m => m.Id == msgId)
                .ExecuteDeleteAsync();
        }
    }

    [RlsPostgreSqlFact]
    public async Task PlatformGlobalWriteFenced_AllowsTenantRead_BlocksAllTenantWrites()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var tenantA = Guid.NewGuid();
        var seededTenantId = Guid.NewGuid();
        var seededFeatureId = Guid.NewGuid();

        await using (var idMig = _fixture.CreateMigratorContext<PostgreSqlIdentityDbContext>())
        {
            idMig.Tenants.Add(
                new Tenant
                {
                    Id = seededTenantId,
                    Name = $"GlobalReadTenant-{suffix}",
                    Code = $"GRT{suffix}".ToUpperInvariant(),
                    IsActive = true,
                }
            );
            await idMig.SaveChangesAsync();
        }

        await using (var entMig = _fixture.CreateMigratorContext<PostgreSqlEntitlementsDbContext>())
        {
            entMig.Features.Add(
                new Feature
                {
                    Id = seededFeatureId,
                    Name = $"Tests.GlobalFenced.{suffix}",
                    Module = "Core",
                    ValueType = FeatureValueType.Boolean,
                    DefaultValue = "true",
                }
            );
            await entMig.SaveChangesAsync();
        }

        try
        {
            var tenantUser = FakeCurrentUser.Authenticated().ForTenant(tenantA);

            await using (
                var idApp = _fixture.CreateAppContext<PostgreSqlIdentityDbContext>(
                    tenantUser,
                    includeWriteGuard: false
                )
            )
            {
                (await idApp.Tenants.IgnoreQueryFilters().CountAsync(t => t.Id == seededTenantId))
                    .Should()
                    .Be(1);
                (
                    await idApp
                        .Tenants.IgnoreQueryFilters()
                        .Where(t => t.Id == seededTenantId)
                        .ExecuteUpdateAsync(s => s.SetProperty(t => t.Name, "HACKED"))
                )
                    .Should()
                    .Be(0);
                (
                    await idApp
                        .Tenants.IgnoreQueryFilters()
                        .Where(t => t.Id == seededTenantId)
                        .ExecuteDeleteAsync()
                )
                    .Should()
                    .Be(0);

                idApp.Tenants.Add(
                    new Tenant
                    {
                        Id = Guid.NewGuid(),
                        Name = "RogueTenant",
                        Code = $"ROGUE{suffix}".ToUpperInvariant(),
                    }
                );
                var insertEx = await Assert.ThrowsAsync<DbUpdateException>(() =>
                    idApp.SaveChangesAsync()
                );
                Assert
                    .IsType<PostgresException>(insertEx.InnerException)
                    .SqlState.Should()
                    .Be("42501");
            }

            await using (
                var entApp = _fixture.CreateAppContext<PostgreSqlEntitlementsDbContext>(
                    tenantUser,
                    includeWriteGuard: false
                )
            )
            {
                (
                    await entApp
                        .Features.IgnoreQueryFilters()
                        .CountAsync(f => f.Id == seededFeatureId)
                )
                    .Should()
                    .Be(1);
                (
                    await entApp
                        .Features.IgnoreQueryFilters()
                        .Where(f => f.Id == seededFeatureId)
                        .ExecuteDeleteAsync()
                )
                    .Should()
                    .Be(0);

                entApp.Features.Add(
                    new Feature
                    {
                        Id = Guid.NewGuid(),
                        Name = $"Tests.Rogue.{suffix}",
                        Module = "Core",
                        ValueType = FeatureValueType.Boolean,
                        DefaultValue = "false",
                    }
                );
                var fEx = await Assert.ThrowsAsync<DbUpdateException>(() =>
                    entApp.SaveChangesAsync()
                );
                Assert.IsType<PostgresException>(fEx.InnerException).SqlState.Should().Be("42501");
            }
        }
        finally
        {
            await using var idClean = _fixture.CreateMigratorContext<PostgreSqlIdentityDbContext>();
            await idClean
                .Tenants.IgnoreQueryFilters()
                .Where(t => t.Id == seededTenantId)
                .ExecuteDeleteAsync();

            await using var entClean =
                _fixture.CreateMigratorContext<PostgreSqlEntitlementsDbContext>();
            await entClean
                .Features.IgnoreQueryFilters()
                .Where(f => f.Id == seededFeatureId)
                .ExecuteDeleteAsync();
        }
    }
}
