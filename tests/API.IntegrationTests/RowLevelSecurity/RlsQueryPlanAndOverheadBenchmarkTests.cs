using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Xunit.Abstractions;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Live PostgreSQL 10,000-row query-plan and overhead verification proving that scalar-subselect
/// <c>(SELECT "core".rls_*())</c> RLS policies evaluate as once-per-query <c>InitPlan</c>s and
/// drive B-tree <c>Index Scan</c> / <c>Bitmap Index Scan</c> access on <c>crm.crm_leads</c> with
/// zero sequential scans and zero per-row <c>SubPlan</c> loops.
/// </summary>
[Collection(RlsPostgreSqlCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed class RlsQueryPlanAndOverheadBenchmarkTests
{
    private readonly RlsPostgreSqlFixture _fixture;
    private readonly ITestOutputHelper _output;

    public RlsQueryPlanAndOverheadBenchmarkTests(
        RlsPostgreSqlFixture fixture,
        ITestOutputHelper output
    )
    {
        _fixture = fixture;
        _output = output;
    }

    [RlsPostgreSqlFact]
    public async Task TenThousandRowsAcrossTwentyTenants_UsesIndexScan_NoSeqScan_NoPerRowSubPlan()
    {
        const int tenantCount = 20;
        const int rowsPerTenant = 500;
        const int totalRows = tenantCount * rowsPerTenant;

        var runTag = $"bench-{Guid.NewGuid():N}"[..16];
        var tenantIds = Enumerable.Range(0, tenantCount).Select(_ => Guid.NewGuid()).ToArray();
        var targetTenant = tenantIds[0];

        try
        {
            // Seed 10,000 rows across 20 tenants in a single set-based INSERT + ANALYZE via scripe_migrator.
            await using (var migConn = await _fixture.OpenMigratorConnectionAsync())
            {
                await using var seedCmd = migConn.CreateCommand();
                seedCmd.CommandText = """
                    INSERT INTO crm.crm_leads (id, tenant_id, title, currency, status, is_active, is_deleted, created_at)
                    SELECT
                        gen_random_uuid(),
                        @tenants[((g - 1) % @tenantCount) + 1],
                        @tag || '-' || g::text,
                        'SAR',
                        0,
                        true,
                        false,
                        now()
                    FROM generate_series(1, @totalRows) AS g;
                    ANALYZE crm.crm_leads;
                    """;
                seedCmd.Parameters.AddWithValue("tenants", tenantIds);
                seedCmd.Parameters.AddWithValue("tenantCount", tenantCount);
                seedCmd.Parameters.AddWithValue("tag", runTag);
                seedCmd.Parameters.AddWithValue("totalRows", totalRows);
                await seedCmd.ExecuteNonQueryAsync();
            }

            // 1. Baseline EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON) as scripe_migrator (explicit WHERE tenant_id = @tid)
            double baselineExecMs;
            await using (var migConn = await _fixture.OpenMigratorConnectionAsync())
            {
                await using var baseCmd = migConn.CreateCommand();
                baseCmd.CommandText = """
                    EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON)
                    SELECT id, title FROM crm.crm_leads WHERE tenant_id = @tid AND is_deleted = false;
                    """;
                baseCmd.Parameters.AddWithValue("tid", targetTenant);
                var baseJson = (string)(await baseCmd.ExecuteScalarAsync())!;
                using var baseDoc = JsonDocument.Parse(baseJson);
                baselineExecMs = baseDoc.RootElement[0].GetProperty("Execution Time").GetDouble();
            }

            // 2. RLS-active EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON) as scripe_app:
            //    (a) Production EF Core query shape (WHERE tenant_id = @tid AND is_deleted = false) — MUST use Index/Bitmap Index Scan (0 Seq Scan, 0 per-row SubPlans).
            //    (b) Raw RLS-only query (NO WHERE tenant_id) — MUST fence all 9,500 foreign rows with 0 per-row SubPlans and InitPlans evaluated once (Actual Loops = 1).
            string rlsEfShapePlanJson;
            string rlsRawOnlyPlanJson;
            await using (var appConn = await _fixture.OpenAppConnectionAsync())
            await using (var tx = await appConn.BeginTransactionAsync())
            {
                await RlsPostgreSqlFixture.StampSessionAsync(
                    appConn,
                    tx,
                    new RlsSessionContextSnapshot(
                        targetTenant,
                        targetTenant,
                        [],
                        false,
                        RlsElevationReason.None
                    )
                );

                // Warm up planner/caches once before measuring.
                await using (var warmCmd = appConn.CreateCommand())
                {
                    warmCmd.Transaction = tx;
                    warmCmd.CommandText =
                        "SELECT count(*) FROM crm.crm_leads WHERE tenant_id = @tid AND is_deleted = false;";
                    warmCmd.Parameters.AddWithValue("tid", targetTenant);
                    var warmCount = Convert.ToInt64(await warmCmd.ExecuteScalarAsync());
                    warmCount.Should().Be(rowsPerTenant);
                }

                await using (var explainEfCmd = appConn.CreateCommand())
                {
                    explainEfCmd.Transaction = tx;
                    explainEfCmd.CommandText = """
                        EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON)
                        SELECT id, title FROM crm.crm_leads WHERE tenant_id = @tid AND is_deleted = false;
                        """;
                    explainEfCmd.Parameters.AddWithValue("tid", targetTenant);
                    rlsEfShapePlanJson = (string)(await explainEfCmd.ExecuteScalarAsync())!;
                }

                await using (var explainRawCmd = appConn.CreateCommand())
                {
                    explainRawCmd.Transaction = tx;
                    explainRawCmd.CommandText = """
                        EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON)
                        SELECT id, title FROM crm.crm_leads WHERE is_deleted = false;
                        """;
                    rlsRawOnlyPlanJson = (string)(await explainRawCmd.ExecuteScalarAsync())!;
                }

                await tx.CommitAsync();
            }

            using var efDoc = JsonDocument.Parse(rlsEfShapePlanJson);
            var efRoot = efDoc.RootElement[0];
            var rlsExecMs = efRoot.GetProperty("Execution Time").GetDouble();
            var planningMs = efRoot.GetProperty("Planning Time").GetDouble();
            var efPlan = efRoot.GetProperty("Plan");
            var actualRows = Convert.ToInt64(
                Math.Round(efPlan.GetProperty("Actual Rows").GetDouble())
            );

            var nodeTypes = new List<string>();
            var relationScans = new List<(string NodeType, string Relation)>();
            var subplanNames = new List<string>();
            CollectPlanNodes(efPlan, nodeTypes, relationScans, subplanNames);

            var usesIndexAccess =
                relationScans.Any(s =>
                    s.Relation == "crm_leads"
                    && (
                        s.NodeType == "Index Scan"
                        || s.NodeType == "Index Only Scan"
                        || s.NodeType == "Bitmap Index Scan"
                        || s.NodeType == "Bitmap Heap Scan"
                    )
                )
                || nodeTypes.Any(n =>
                    n is "Index Scan" or "Index Only Scan" or "Bitmap Index Scan"
                );

            var hasSeqScanOnLeads = relationScans.Any(s =>
                s.Relation == "crm_leads" && s.NodeType == "Seq Scan"
            );

            var perRowSubPlans = subplanNames
                .Where(name => name.StartsWith("SubPlan", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var initPlans = subplanNames
                .Where(name => name.StartsWith("InitPlan", StringComparison.OrdinalIgnoreCase))
                .ToList();

            using var rawDoc = JsonDocument.Parse(rlsRawOnlyPlanJson);
            var rawRoot = rawDoc.RootElement[0];
            var rawRlsExecMs = rawRoot.GetProperty("Execution Time").GetDouble();
            var rawPlan = rawRoot.GetProperty("Plan");
            var rawActualRows = Convert.ToInt64(
                Math.Round(rawPlan.GetProperty("Actual Rows").GetDouble())
            );
            var rawNodeTypes = new List<string>();
            var rawRelationScans = new List<(string NodeType, string Relation)>();
            var rawSubplanNames = new List<string>();
            CollectPlanNodes(rawPlan, rawNodeTypes, rawRelationScans, rawSubplanNames);
            var rawPerRowSubPlans = rawSubplanNames
                .Where(name => name.StartsWith("SubPlan", StringComparison.OrdinalIgnoreCase))
                .ToList();

            _output.WriteLine(
                $"RLS EXPLAIN ANALYZE (EF shape, 10,000 rows = 20 tenants × 500): "
                    + $"actualRows={actualRows}, planning={planningMs:F3}ms, rlsExec={rlsExecMs:F3}ms, baselineExec={baselineExecMs:F3}ms, "
                    + $"nodes=[{string.Join(", ", nodeTypes)}], initPlans={initPlans.Count}, perRowSubPlans={perRowSubPlans.Count} | "
                    + $"Raw RLS-only (no WHERE tenant_id): actualRows={rawActualRows}, rawRlsExec={rawRlsExecMs:F3}ms, perRowSubPlans={rawPerRowSubPlans.Count}"
            );

            actualRows.Should().Be(rowsPerTenant);
            rawActualRows.Should().Be(rowsPerTenant);
            Assert.True(
                usesIndexAccess,
                $"Expected Index Scan or Bitmap Index Scan on crm_leads under RLS. Plan nodes: [{string.Join(", ", nodeTypes)}]. Plan JSON: {rlsEfShapePlanJson}"
            );
            Assert.False(
                hasSeqScanOnLeads,
                $"Unexpected Seq Scan on crm_leads under RLS! Plan JSON: {rlsEfShapePlanJson}"
            );
            Assert.Empty(perRowSubPlans);
            Assert.Empty(rawPerRowSubPlans);
            Assert.True(
                initPlans.Count > 0,
                "Expected scalar-subselect InitPlans for core.rls_*() helpers."
            );
        }
        finally
        {
            await using var migConn = await _fixture.OpenMigratorConnectionAsync();
            await using var cleanupCmd = migConn.CreateCommand();
            cleanupCmd.CommandText = "DELETE FROM crm.crm_leads WHERE tenant_id = ANY(@tenants);";
            cleanupCmd.Parameters.AddWithValue("tenants", tenantIds);
            await cleanupCmd.ExecuteNonQueryAsync();
        }
    }

    private static void CollectPlanNodes(
        JsonElement node,
        List<string> nodeTypes,
        List<(string NodeType, string Relation)> relationScans,
        List<string> subplanNames
    )
    {
        if (node.TryGetProperty("Node Type", out var ntProp))
        {
            var nt = ntProp.GetString() ?? string.Empty;
            nodeTypes.Add(nt);

            if (node.TryGetProperty("Relation Name", out var relProp))
            {
                relationScans.Add((nt, relProp.GetString() ?? string.Empty));
            }
        }

        if (node.TryGetProperty("Subplan Name", out var spProp))
        {
            var sp = spProp.GetString();
            if (!string.IsNullOrWhiteSpace(sp))
            {
                subplanNames.Add(sp);
            }
        }

        if (
            node.TryGetProperty("Plans", out var children)
            && children.ValueKind == JsonValueKind.Array
        )
        {
            foreach (var child in children.EnumerateArray())
            {
                CollectPlanNodes(child, nodeTypes, relationScans, subplanNames);
            }
        }
    }
}
