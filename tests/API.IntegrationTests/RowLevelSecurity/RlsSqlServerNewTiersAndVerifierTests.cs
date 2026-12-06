using AstraFlow.Assertions;
using Core.Application.RowLevelSecurity;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity.Provisioning;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TestCommon.Authorization;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Live SQL Server 17 zero-mock verification covering H-2 Hierarchy Write-Blocking (<c>33504</c>),
/// <c>PlatformOnly</c>, <c>OutboxWriteAppend</c>, <c>PlatformGlobalWriteFenced</c>,
/// 2-hop <c>Marketplace</c> chains, <see cref="RlsRuntimeRoleVerifier"/>, and <see cref="RlsVerificationProbe"/>.
/// </summary>
[Collection(RlsSqlServerCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed class RlsSqlServerNewTiersAndVerifierTests
{
    private readonly RlsSqlServerFixture _fixture;

    public RlsSqlServerNewTiersAndVerifierTests(RlsSqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    [RlsSqlServerFact]
    public async Task SqlServer_HierarchyWriteBlock_And_AllNewTiers_And_TwoHopMarketplace_Enforced()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var parentTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();
        var parentLeadId = Guid.NewGuid();
        var childLeadId = Guid.NewGuid();
        var pendingId = Guid.NewGuid();
        var featureId = Guid.NewGuid();
        var outboxId = Guid.NewGuid();
        var devBId = Guid.NewGuid();
        var listingBPubId = Guid.NewGuid();
        var subBPubId = Guid.NewGuid();

        await using (var crmMig = _fixture.CreateMigratorContext<SqlServerCRMDbContext>())
        {
            crmMig.Leads.AddRange(
                new CrmLead
                {
                    Id = parentLeadId,
                    TenantId = parentTenant,
                    Title = $"SqlP-{suffix}",
                    Currency = "SAR",
                },
                new CrmLead
                {
                    Id = childLeadId,
                    TenantId = childTenant,
                    Title = $"SqlC-{suffix}",
                    Currency = "SAR",
                }
            );
            await crmMig.SaveChangesAsync();
        }

        await using (var entMig = _fixture.CreateMigratorContext<SqlServerEntitlementsDbContext>())
        {
            entMig.PendingSignupSessions.Add(
                new PendingSignupSession
                {
                    Id = pendingId,
                    SessionId = $"sql_cs_{suffix}",
                    EditionId = "sports-enterprise",
                    BillingCycle = "Monthly",
                    ContactEmail = $"sql-{suffix}@example.test",
                    ExpiresAt = DateTime.UtcNow.AddHours(1),
                }
            );
            entMig.Features.Add(
                new Feature
                {
                    Id = featureId,
                    Name = $"Sql.GlobalFenced.{suffix}",
                    Module = "Core",
                    ValueType = FeatureValueType.Boolean,
                    DefaultValue = "true",
                }
            );
            await entMig.SaveChangesAsync();
        }

        await using (var mktMig = _fixture.CreateMigratorContext<SqlServerMarketplaceDbContext>())
        {
            mktMig.DeveloperProfiles.Add(
                new DeveloperProfile
                {
                    Id = devBId,
                    TenantId = childTenant,
                    DeveloperName = $"SqlDev-{suffix}",
                }
            );
            mktMig.AppListings.Add(
                new AppListing
                {
                    Id = listingBPubId,
                    PluginId = Guid.NewGuid(),
                    DeveloperProfileId = devBId,
                    Name = $"SqlApp-{suffix}",
                    Version = "1.0.0",
                    IsPublished = true,
                }
            );
            mktMig.AppSubmissions.Add(
                new AppSubmission
                {
                    Id = subBPubId,
                    AppListingId = listingBPubId,
                    PluginVersionId = Guid.NewGuid(),
                    Status = SubmissionStatus.Approved,
                    SubmittedAt = DateTime.UtcNow,
                }
            );
            await mktMig.SaveChangesAsync();
        }

        try
        {
            var parentUser = FakeCurrentUser.Authenticated().ForTenant(parentTenant);

            // H-2 Hierarchy: read parent + child, child DML blocked (0 rows on UPDATE/DELETE, 33504 on INSERT), reverts on Dispose.
            using (RlsHierarchyScope.Begin([parentTenant, childTenant]))
            {
                await using (
                    var crmRead = _fixture.CreateAppContext<SqlServerCRMDbContext>(parentUser)
                )
                {
                    var ids = await crmRead
                        .Leads.IgnoreQueryFilters()
                        .Where(l => l.Id == parentLeadId || l.Id == childLeadId)
                        .Select(l => l.Id)
                        .ToListAsync();
                    Assert.Equal(2, ids.Count);
                    Assert.Contains(parentLeadId, ids);
                    Assert.Contains(childLeadId, ids);

                    var updChildEx = await Assert.ThrowsAsync<SqlException>(() =>
                        crmRead
                            .Leads.IgnoreQueryFilters()
                            .Where(l => l.Id == childLeadId)
                            .ExecuteUpdateAsync(s => s.SetProperty(l => l.Title, "TAMPERED"))
                    );
                    updChildEx.Number.Should().Be(33504);

                    var delChildEx = await Assert.ThrowsAsync<SqlException>(() =>
                        crmRead
                            .Leads.IgnoreQueryFilters()
                            .Where(l => l.Id == childLeadId)
                            .ExecuteDeleteAsync()
                    );
                    delChildEx.Number.Should().Be(33504);
                }

                await using (
                    var crmInsert = _fixture.CreateAppContext<SqlServerCRMDbContext>(
                        parentUser,
                        includeWriteGuard: false
                    )
                )
                {
                    crmInsert.Leads.Add(
                        new CrmLead
                        {
                            Id = Guid.NewGuid(),
                            TenantId = childTenant,
                            Title = "Forged",
                            Currency = "SAR",
                        }
                    );
                    var dbEx = await Assert.ThrowsAsync<DbUpdateException>(() =>
                        crmInsert.SaveChangesAsync()
                    );
                    Assert.IsType<SqlException>(dbEx.InnerException).Number.Should().Be(33504);
                }
            }

            await using (
                var crmAfter = _fixture.CreateAppContext<SqlServerCRMDbContext>(parentUser)
            )
            {
                (await crmAfter.Leads.IgnoreQueryFilters().CountAsync(l => l.Id == childLeadId))
                    .Should()
                    .Be(0);
            }

            // PlatformOnly + PlatformGlobalWriteFenced (BLOCK PREDICATE 33504 on INSERT/UPDATE/DELETE!)
            await using (
                var entApp = _fixture.CreateAppContext<SqlServerEntitlementsDbContext>(
                    parentUser,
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
                (await entApp.Features.IgnoreQueryFilters().CountAsync(f => f.Id == featureId))
                    .Should()
                    .Be(1);

                var featUpdateEx = await Assert.ThrowsAsync<SqlException>(() =>
                    entApp
                        .Features.IgnoreQueryFilters()
                        .Where(f => f.Id == featureId)
                        .ExecuteUpdateAsync(s => s.SetProperty(f => f.DefaultValue, "false"))
                );
                featUpdateEx.Number.Should().Be(33504);

                var featDeleteEx = await Assert.ThrowsAsync<SqlException>(() =>
                    entApp
                        .Features.IgnoreQueryFilters()
                        .Where(f => f.Id == featureId)
                        .ExecuteDeleteAsync()
                );
                featDeleteEx.Number.Should().Be(33504);
            }

            // OutboxWriteAppend: tenant appends successfully, cannot read or mutate, anonymous blocked with 33504, worker reads.
            await using (
                var idTenant = _fixture.CreateAppContext<SqlServerIdentityDbContext>(
                    parentUser,
                    includeWriteGuard: false
                )
            )
            {
                idTenant.OutboxMessages.Add(
                    new OutboxMessage
                    {
                        Id = outboxId,
                        Type = "Sql.Evt",
                        Content = "{}",
                        OccurredOn = DateTime.UtcNow,
                    }
                );
                await idTenant.SaveChangesAsync();
                (
                    await idTenant
                        .OutboxMessages.IgnoreQueryFilters()
                        .CountAsync(o => o.Id == outboxId)
                )
                    .Should()
                    .Be(0);
            }

            await using (
                var idAnon = _fixture.CreateAppContext<SqlServerIdentityDbContext>(
                    FakeCurrentUser.Anonymous(),
                    includeWriteGuard: false
                )
            )
            {
                idAnon.OutboxMessages.Add(
                    new OutboxMessage
                    {
                        Id = Guid.NewGuid(),
                        Type = "Sql.Anon",
                        Content = "{}",
                        OccurredOn = DateTime.UtcNow,
                    }
                );
                var dbEx = await Assert.ThrowsAsync<DbUpdateException>(() =>
                    idAnon.SaveChangesAsync()
                );
                Assert.IsType<SqlException>(dbEx.InnerException).Number.Should().Be(33504);
            }

            await using (
                var idWorker = _fixture.CreateAppContext<SqlServerIdentityDbContext>(
                    FakeCurrentUser.Anonymous(),
                    includeWriteGuard: false
                )
            )
            using (
                RlsElevationScope.BeginAmbient(RlsElevationReason.BackgroundJob, "SQL outbox read")
            )
            {
                (
                    await idWorker
                        .OutboxMessages.IgnoreQueryFilters()
                        .CountAsync(o => o.Id == outboxId)
                )
                    .Should()
                    .Be(1);
            }

            // 2-hop Marketplace: parent sees published listing, 0 submissions, write to foreign listing blocked with 33504.
            await using (
                var mktApp = _fixture.CreateAppContext<SqlServerMarketplaceDbContext>(
                    parentUser,
                    includeWriteGuard: false
                )
            )
            {
                (
                    await mktApp
                        .AppListings.IgnoreQueryFilters()
                        .CountAsync(x => x.Id == listingBPubId)
                )
                    .Should()
                    .Be(1);
                (
                    await mktApp
                        .AppSubmissions.IgnoreQueryFilters()
                        .CountAsync(x => x.Id == subBPubId)
                )
                    .Should()
                    .Be(0);
                var updEx = await Assert.ThrowsAsync<SqlException>(() =>
                    mktApp
                        .AppListings.IgnoreQueryFilters()
                        .Where(x => x.Id == listingBPubId)
                        .ExecuteUpdateAsync(s => s.SetProperty(x => x.Name, "HACKED"))
                );
                updEx.Number.Should().Be(33504);
            }
        }
        finally
        {
            await using var crmClean = _fixture.CreateMigratorContext<SqlServerCRMDbContext>();
            await crmClean
                .Leads.IgnoreQueryFilters()
                .Where(l => l.Id == parentLeadId || l.Id == childLeadId)
                .ExecuteDeleteAsync();

            await using var entClean =
                _fixture.CreateMigratorContext<SqlServerEntitlementsDbContext>();
            await entClean
                .PendingSignupSessions.IgnoreQueryFilters()
                .Where(p => p.Id == pendingId)
                .ExecuteDeleteAsync();
            await entClean
                .Features.IgnoreQueryFilters()
                .Where(f => f.Id == featureId)
                .ExecuteDeleteAsync();

            await using var idClean = _fixture.CreateMigratorContext<SqlServerIdentityDbContext>();
            await idClean
                .OutboxMessages.IgnoreQueryFilters()
                .Where(o => o.Id == outboxId)
                .ExecuteDeleteAsync();

            await using var mktClean =
                _fixture.CreateMigratorContext<SqlServerMarketplaceDbContext>();
            await mktClean
                .AppSubmissions.IgnoreQueryFilters()
                .Where(x => x.Id == subBPubId)
                .ExecuteDeleteAsync();
            await mktClean
                .AppListings.IgnoreQueryFilters()
                .Where(x => x.Id == listingBPubId)
                .ExecuteDeleteAsync();
            await mktClean
                .DeveloperProfiles.IgnoreQueryFilters()
                .Where(x => x.Id == devBId)
                .ExecuteDeleteAsync();
        }
    }

    [RlsSqlServerFact]
    public async Task SqlServer_RuntimeRoleVerifier_And_VerificationProbe_Enforced()
    {
        await using (
            var appProvider = _fixture.BuildVerificationServiceProvider(
                useMigratorConnection: false
            )
        )
        {
            var verifier = CreateVerifier(appProvider, "Testing");
            await verifier.StartAsync(CancellationToken.None);

            var probe = appProvider.GetRequiredService<RlsVerificationProbe>();
            var report = await probe.ProbeAsync(
                appProvider,
                moduleName: null,
                "Testing",
                runCanary: true,
                CancellationToken.None
            );
            report.Ok.Should().BeTrue();
            report.CoveragePercent.Should().Be(100.0);
            Assert.True(report.CanaryIsolationPassed);
            report.Modules.Count.Should().Be(_fixture.AllManagedContexts.Count);
        }

        await using (
            var migProvider = _fixture.BuildVerificationServiceProvider(useMigratorConnection: true)
        )
        {
            var verifier = CreateVerifier(migProvider, "Testing");
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                verifier.StartAsync(CancellationToken.None)
            );
        }

        try
        {
            await using var migProvider = _fixture.BuildVerificationServiceProvider(
                useMigratorConnection: true
            );
            await migProvider
                .GetRequiredService<RlsPolicyProvisioner>()
                .ApplyAsync(migProvider, "CRM", RlsEnforcementMode.Audit, "Testing", dryRun: false);

            await using var appProvider = _fixture.BuildVerificationServiceProvider(
                useMigratorConnection: false
            );
            var probe = appProvider.GetRequiredService<RlsVerificationProbe>();

            var auditStatusReport = await probe.ProbeAsync(
                appProvider,
                "CRM",
                "Testing",
                runCanary: false,
                CancellationToken.None
            );
            auditStatusReport.CoveragePercent.Should().BeLessThan(100.0);
            auditStatusReport.Modules[0].ProtectedTables.Should().Be(0);
            auditStatusReport.Modules[0].Status.Should().Be("unprotected");

            var auditVerifyReport = await probe.ProbeAsync(
                appProvider,
                "CRM",
                "Testing",
                runCanary: true,
                CancellationToken.None
            );
            auditVerifyReport.Ok.Should().BeFalse();
            auditVerifyReport.CoveragePercent.Should().BeLessThan(100.0);
        }
        finally
        {
            await using var restoreProvider = _fixture.BuildVerificationServiceProvider(
                useMigratorConnection: true
            );
            var restored = await restoreProvider
                .GetRequiredService<RlsPolicyProvisioner>()
                .ApplyAsync(
                    restoreProvider,
                    "CRM",
                    RlsEnforcementMode.Enforce,
                    "Testing",
                    dryRun: false
                );
            restored.Ok.Should().BeTrue();
        }
    }

    private static RlsRuntimeRoleVerifier CreateVerifier(ServiceProvider provider, string env) =>
        new(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(
                new RowLevelSecurityOptions
                {
                    Enabled = true,
                    EnforcementMode = RlsEnforcementMode.Enforce,
                    VerifyRuntimeRoleOnStartup = true,
                }
            ),
            NullLogger<RlsRuntimeRoleVerifier>.Instance,
            new StubEnv(env),
            provider.GetRequiredService<RlsDbContextRegistry>()
        );

    private sealed class StubEnv(string env) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = env;
        public string ApplicationName { get; set; } = "SCRIPE.API.IntegrationTests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
