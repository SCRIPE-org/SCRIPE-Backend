using AstraFlow.Assertions;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity.Provisioning;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Live PostgreSQL 18.6 verification covering all 22 SCRIPE DbContexts (377/377 protected physical tables,
/// including separate-table owned entities), startup <see cref="RlsRuntimeRoleVerifier"/> fail-closed guards,
/// and <see cref="RlsVerificationProbe"/> enforcement checks (including detection of Audit-mode downgrades).
/// </summary>
[Collection(RlsPostgreSqlCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed class RlsAllModuleCoverageAndVerifierTests
{
    private readonly RlsPostgreSqlFixture _fixture;

    public RlsAllModuleCoverageAndVerifierTests(RlsPostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [RlsPostgreSqlFact]
    public async Task All22Modules_All377ProtectedTables_HaveEnableForceAnd4Policies_AndHistoryLockedDown()
    {
        var specsByTable = new Dictionary<(string Schema, string Table), RlsEntityPolicySpec>();

        await using (
            var sp = _fixture.BuildVerificationServiceProvider(useMigratorConnection: true)
        )
        {
            var registry = sp.GetRequiredService<RlsPolicyRegistry>();
            await using var scope = sp.CreateAsyncScope();
            foreach (var (moduleName, contextType) in _fixture.AllManagedContexts)
            {
                var ctx = (DbContext)scope.ServiceProvider.GetRequiredService(contextType);
                foreach (var entry in registry.ResolveAllFromModel(ctx.Model, moduleName))
                {
                    specsByTable[(entry.Schema, entry.TableName)] = entry.Spec;
                }
            }
        }

        // 383 -> 377 after retiring 6 Identity customization tables in SCRIPE-834.
        specsByTable.Count.Should().Be(377);
        specsByTable
            .Keys.Select(k => k.Schema)
            .Distinct()
            .Count()
            .Should()
            .BeGreaterThanOrEqualTo(22);

        var dbCatalogState =
            new Dictionary<
                (string Schema, string Table),
                (bool Rls, bool Force, int Policies, int EnforcingReads, int EnforcingWrites)
            >();
        var coreFunctions = new List<(string Name, bool SecDef, string? Config, bool CanExecute)>();

        await using var migConn = await _fixture.OpenMigratorConnectionAsync();
        await using (var cmd = migConn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT
                    n.nspname,
                    c.relname,
                    c.relrowsecurity,
                    c.relforcerowsecurity,
                    COUNT(p.oid)::int AS total_policies,
                    COUNT(p.oid) FILTER (
                        WHERE p.polcmd = 'r'
                          AND pg_get_expr(p.polqual, p.polrelid) IS DISTINCT FROM 'true'
                    )::int AS enforcing_reads,
                    COUNT(p.oid) FILTER (
                        WHERE (p.polcmd IN ('a', 'w') AND pg_get_expr(p.polwithcheck, p.polrelid) IS DISTINCT FROM 'true')
                           OR (p.polcmd = 'd' AND pg_get_expr(p.polqual, p.polrelid) IS DISTINCT FROM 'true')
                    )::int AS enforcing_writes
                FROM pg_catalog.pg_class c
                JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
                LEFT JOIN pg_catalog.pg_policy p ON p.polrelid = c.oid
                WHERE c.relkind IN ('r', 'p')
                  AND n.nspname NOT IN ('pg_catalog', 'information_schema', 'public', 'hangfire')
                GROUP BY n.nspname, c.relname, c.relrowsecurity, c.relforcerowsecurity;
                """;
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                dbCatalogState[(reader.GetString(0), reader.GetString(1))] = (
                    reader.GetBoolean(2),
                    reader.GetBoolean(3),
                    reader.GetInt32(4),
                    reader.GetInt32(5),
                    reader.GetInt32(6)
                );
            }
        }

        var missingOrUnforced = specsByTable
            .Select(kvp =>
            {
                if (!dbCatalogState.TryGetValue(kvp.Key, out var st))
                    return $"{kvp.Key.Schema}.{kvp.Key.Table}: table missing";

                var expectedReads =
                    kvp.Value.Tier == RlsTableTier.PlatformGlobalWriteFenced ? 0 : 1;
                return
                    !st.Rls
                    || !st.Force
                    || st.Policies != 4
                    || st.EnforcingWrites != 3
                    || st.EnforcingReads != expectedReads
                    ? $"{kvp.Key.Schema}.{kvp.Key.Table}: rls={st.Rls}, force={st.Force}, policies={st.Policies}, reads={st.EnforcingReads}, writes={st.EnforcingWrites}"
                    : null;
            })
            .Where(s => s is not null)
            .ToList();
        missingOrUnforced.Should().BeEmpty();

        // Guard the converse: no physical table in any module schema may escape RlsPolicyRegistry discovery.
        var untrackedDbTables = dbCatalogState
            .Keys.Where(k => !specsByTable.ContainsKey(k))
            .Select(k => $"{k.Schema}.{k.Table}")
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToList();
        untrackedDbTables.Should().BeEmpty();

        // Verify all 6 core.rls_* helper functions exist with SECURITY INVOKER + pinned search_path.
        await using (var fnCmd = migConn.CreateCommand())
        {
            fnCmd.CommandText = $"""
                SELECT p.proname, p.prosecdef, array_to_string(p.proconfig, ','),
                       pg_catalog.has_function_privilege('{_fixture.AppRoleName}', p.oid, 'EXECUTE')
                FROM pg_catalog.pg_proc p
                JOIN pg_catalog.pg_namespace n ON n.oid = p.pronamespace
                WHERE n.nspname = 'core' AND p.proname LIKE 'rls\_%' ESCAPE '\';
                """;
            await using var fnReader = await fnCmd.ExecuteReaderAsync();
            while (await fnReader.ReadAsync())
            {
                coreFunctions.Add(
                    (
                        fnReader.GetString(0),
                        fnReader.GetBoolean(1),
                        fnReader.IsDBNull(2) ? null : fnReader.GetString(2),
                        fnReader.GetBoolean(3)
                    )
                );
            }
        }

        coreFunctions.Count.Should().Be(6);
        foreach (var fn in coreFunctions)
        {
            fn.SecDef.Should().BeFalse();
            fn.CanExecute.Should().BeTrue();
            fn.Config.Should().Contain("search_path=");
        }

        // Verify public."__EFMigrationsHistory" is completely locked down for scripe_app.
        await using var appConn = await _fixture.OpenAppConnectionAsync();
        await using var historyCmd = appConn.CreateCommand();
        historyCmd.CommandText = "SELECT COUNT(*) FROM public.\"__EFMigrationsHistory\";";
        var ex = await Assert.ThrowsAsync<PostgresException>(() => historyCmd.ExecuteScalarAsync());
        ex.SqlState.Should().Be("42501");
    }

    [RlsPostgreSqlFact]
    public async Task RuntimeRoleVerifier_StartAsync_PassesAcrossAll22AppContexts_AndFailsClosedOnMigrator()
    {
        // 1. scripe_app across all 22 DbContexts passes strict verification in Testing.
        await using (
            var appProvider = _fixture.BuildVerificationServiceProvider(
                useMigratorConnection: false
            )
        )
        {
            var verifier = CreateVerifier(appProvider, "Testing", allowDevUnrestricted: false);
            await verifier.StartAsync(CancellationToken.None);

            await using var scope = appProvider.CreateAsyncScope();
            var coreProbe = await verifier.VerifyAsync(
                scope.ServiceProvider.GetRequiredService<PostgreSqlCoreDbContext>(),
                CancellationToken.None
            );
            coreProbe.Skipped.Should().BeFalse();
            coreProbe.HasBypassPrivilege.Should().BeFalse();
            coreProbe.DatabasePrincipal.Should().Be(_fixture.AppRoleName);

            var idProbe = await verifier.VerifyAsync(
                scope.ServiceProvider.GetRequiredService<PostgreSqlIdentityDbContext>(),
                CancellationToken.None
            );
            idProbe.HasBypassPrivilege.Should().BeFalse();
        }

        // 2. scripe_migrator MUST fail closed in Testing even when AllowUnrestrictedRuntimeRoleInDevelopment = true.
        await using (
            var migTestingProvider = _fixture.BuildVerificationServiceProvider(
                useMigratorConnection: true,
                opt => opt.AllowUnrestrictedRuntimeRoleInDevelopment = true
            )
        )
        {
            var verifier = CreateVerifier(
                migTestingProvider,
                "Testing",
                allowDevUnrestricted: true
            );
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                verifier.StartAsync(CancellationToken.None)
            );
        }

        // 3. scripe_migrator MUST fail closed in Development when AllowUnrestrictedRuntimeRoleInDevelopment = false.
        await using (
            var migDevProvider = _fixture.BuildVerificationServiceProvider(
                useMigratorConnection: true,
                opt => opt.AllowUnrestrictedRuntimeRoleInDevelopment = false
            )
        )
        {
            var verifier = CreateVerifier(
                migDevProvider,
                "Development",
                allowDevUnrestricted: false
            );
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                verifier.StartAsync(CancellationToken.None)
            );
        }
    }

    [RlsPostgreSqlFact]
    public async Task VerificationProbe_Reports100PercentUnderEnforce_AndDetectsAuditDowngrade()
    {
        // 1. Enforce mode across all 22 modules reports 100% coverage + canary isolation passed.
        await using (
            var appProvider = _fixture.BuildVerificationServiceProvider(
                useMigratorConnection: false
            )
        )
        {
            var probe = appProvider.GetRequiredService<RlsVerificationProbe>();
            var report = await probe.ProbeAsync(
                appProvider,
                moduleName: null,
                environmentName: "Testing",
                runCanary: true,
                CancellationToken.None
            );

            report.Ok.Should().BeTrue();
            report.CoveragePercent.Should().Be(100.0);
            Assert.True(report.CanaryIsolationPassed);
            report.Modules.Count.Should().Be(22);
            report.Role.IsRestricted.Should().BeTrue();
            report.Role.IsSuperuser.Should().BeFalse();
            report.Role.CanBypassRls.Should().BeFalse();
            report
                .Modules.Should()
                .AllSatisfy(m =>
                {
                    m.TotalTables.Should().BeGreaterThan(0);
                    m.ProtectedTables.Should().Be(m.TotalTables);
                    m.ForcedTables.Should().Be(m.TotalTables);
                    m.MissingPolicies.Should().BeEmpty();
                });
        }

        // 2. Downgrading Venue policies to Audit mode MUST drop Venue below 100% and fail Ok!
        try
        {
            await using var migProvider = _fixture.BuildVerificationServiceProvider(
                useMigratorConnection: true
            );
            var auditApply = await migProvider
                .GetRequiredService<RlsPolicyProvisioner>()
                .ApplyAsync(
                    migProvider,
                    "Venue",
                    RlsEnforcementMode.Audit,
                    "Testing",
                    dryRun: false
                );
            auditApply.Ok.Should().BeTrue();

            await using var appProvider = _fixture.BuildVerificationServiceProvider(
                useMigratorConnection: false
            );
            var probe = appProvider.GetRequiredService<RlsVerificationProbe>();

            var auditStatusReport = await probe.ProbeAsync(
                appProvider,
                "Venue",
                "Testing",
                runCanary: false,
                CancellationToken.None
            );
            auditStatusReport.CoveragePercent.Should().BeLessThan(100.0);
            auditStatusReport.Modules.Count.Should().Be(1);
            auditStatusReport.Modules[0].ProtectedTables.Should().Be(0);
            auditStatusReport.Modules[0].Status.Should().Be("unprotected");

            var auditVerifyReport = await probe.ProbeAsync(
                appProvider,
                "Venue",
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
                    "Venue",
                    RlsEnforcementMode.Enforce,
                    "Testing",
                    dryRun: false
                );
            restored.Ok.Should().BeTrue();
            await RlsFixtureSupport.GrantAllPostgreSqlSchemasAsync(
                _fixture.MigratorConnectionString,
                _fixture.AppRoleName
            );
        }
    }

    private static RlsRuntimeRoleVerifier CreateVerifier(
        ServiceProvider provider,
        string environmentName,
        bool allowDevUnrestricted
    )
    {
        var opts = Options.Create(
            new RowLevelSecurityOptions
            {
                Enabled = true,
                EnforcementMode = RlsEnforcementMode.Enforce,
                VerifyRuntimeRoleOnStartup = true,
                AllowUnrestrictedRuntimeRoleInDevelopment = allowDevUnrestricted,
            }
        );

        return new RlsRuntimeRoleVerifier(
            provider.GetRequiredService<IServiceScopeFactory>(),
            opts,
            NullLogger<RlsRuntimeRoleVerifier>.Instance,
            new StubHostEnvironment(environmentName),
            provider.GetRequiredService<RlsDbContextRegistry>()
        );
    }

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "SCRIPE.API.IntegrationTests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
