using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Verification;

/// <summary>
/// Inspects a single registered SCRIPE module <see cref="DbContext"/> against live database catalogs
/// to evaluate table-level RLS protection and locate canary isolation targets.
/// </summary>
internal static class RlsModuleCoverageInspector
{
    public static async Task<(
        RlsModuleCoverageReport Report,
        int RequiredCount,
        int ProtectedCount,
        ResolvedRlsTableSpec? PopulatedCanary,
        RlsSyntheticCanaryTarget? SyntheticCanary
    )> InspectTargetAsync(
        RlsPolicyRegistry registry,
        IServiceProvider serviceProvider,
        DatabaseOptions dbOptions,
        RlsDbContextRegistration target,
        bool runCanary,
        bool needPopulatedCanary,
        bool needSyntheticCanary,
        List<string> errors,
        ILogger logger,
        CancellationToken cancellationToken
    )
    {
        var provider = dbOptions.GetModuleProvider(target.ModuleName);
        var inspectConnStr = dbOptions.GetMigrationConnectionString(target.ModuleName);
        if (string.IsNullOrWhiteSpace(inspectConnStr))
        {
            inspectConnStr = dbOptions.GetConnectionString(target.ModuleName);
        }

        try
        {
            await using var scope = serviceProvider.CreateAsyncScope();
            var dbContext = (DbContext)scope.ServiceProvider.GetRequiredService(target.ContextType);
            var resolvedTables = registry.ResolveAllFromModel(dbContext.Model, target.ModuleName);
            var requiredTables = resolvedTables.Where(t => t.RequiresRlsPolicy).ToList();
            var schema = resolvedTables.FirstOrDefault()?.Schema
                ?? dbOptions.GetSchema(target.ModuleName)
                ?? target.ModuleName.ToLowerInvariant();

            if (string.IsNullOrWhiteSpace(inspectConnStr))
            {
                var missing = requiredTables.Select(t => $"{t.Schema}.{t.TableName}").ToList();
                errors.Add($"[{target.ModuleName}] No database connection string configured.");
                return (
                    new RlsModuleCoverageReport(
                        target.ModuleName,
                        schema,
                        requiredTables.Count,
                        0,
                        0,
                        missing,
                        "error"
                    ),
                    requiredTables.Count,
                    0,
                    null,
                    null
                );
            }

            await using var inspectConn = RlsDdlIdentifierHelper.CreatePrivilegedConnection(
                provider,
                inspectConnStr
            );
            await inspectConn.OpenAsync(cancellationToken);

            var liveStates = await RlsLiveCatalogProbe.QueryLiveTableStatesAsync(
                inspectConn,
                provider,
                requiredTables,
                cancellationToken
            );

            var protectedCount = 0;
            var forcedCount = 0;
            var missingPolicies = new List<string>();
            var protectedTablesInModule = new List<ResolvedRlsTableSpec>();

            foreach (var table in requiredTables)
            {
                var key = RlsLiveCatalogProbe.BuildTableLookupKey(table.Schema, table.TableName);
                if (!liveStates.TryGetValue(key, out var state))
                {
                    missingPolicies.Add($"{table.Schema}.{table.TableName} (table missing)");
                    continue;
                }

                if (state.RlsForced)
                {
                    forcedCount++;
                }

                if (EvaluateTableProtection(provider, state))
                {
                    protectedCount++;
                    protectedTablesInModule.Add(table);
                }
                else
                {
                    var reason = !string.IsNullOrWhiteSpace(state.DiagnosticDetail)
                        ? state.DiagnosticDetail
                        : $"rls={state.RlsEnabled}, force={state.RlsForced}, policies={state.PolicyCount}, writeProtected={state.WriteProtected}";
                    missingPolicies.Add($"{table.Schema}.{table.TableName} ({reason})");
                }
            }

            ResolvedRlsTableSpec? populatedCanary = null;
            if (runCanary && needPopulatedCanary && protectedTablesInModule.Count > 0)
            {
                var orderedCandidates = protectedTablesInModule
                    .Where(t =>
                        t.Spec.Tier is RlsTableTier.StrictTenant or RlsTableTier.HybridStrict
                        && !string.IsNullOrWhiteSpace(t.TenantColumnName)
                    )
                    .OrderBy(t => t.Spec.Tier == RlsTableTier.StrictTenant ? 0 : 1);

                foreach (var candidate in orderedCandidates)
                {
                    if (
                        await RlsCanaryIsolationProbe.HasAtLeastOneTenantRowAsync(
                            inspectConn,
                            provider,
                            candidate,
                            cancellationToken
                        )
                    )
                    {
                        populatedCanary = candidate;
                        break;
                    }
                }
            }

            var syntheticCanary =
                runCanary && needSyntheticCanary && protectedTablesInModule.Count > 0
                    ? RlsCanaryIsolationProbe.TryResolveSyntheticCanaryTarget(
                        dbContext.Model,
                        target.ModuleName,
                        provider,
                        protectedTablesInModule
                    )
                    : null;

            var status =
                missingPolicies.Count == 0
                    ? "protected"
                    : (protectedCount > 0 ? "partial" : "unprotected");

            if (runCanary && missingPolicies.Count > 0)
            {
                errors.Add(
                    $"[{target.ModuleName}] {missingPolicies.Count} table(s) missing full RLS protection."
                );
            }

            return (
                new RlsModuleCoverageReport(
                    target.ModuleName,
                    schema,
                    requiredTables.Count,
                    protectedCount,
                    forcedCount,
                    missingPolicies,
                    status
                ),
                requiredTables.Count,
                protectedCount,
                populatedCanary,
                syntheticCanary
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "RLS inspection failed for module '{Module}'.", target.ModuleName);
            errors.Add($"[{target.ModuleName}] {ex.Message}");
            return (
                new RlsModuleCoverageReport(
                    target.ModuleName,
                    dbOptions.GetSchema(target.ModuleName) ?? target.ModuleName.ToLowerInvariant(),
                    0,
                    0,
                    0,
                    [],
                    "error"
                ),
                0,
                0,
                null,
                null
            );
        }
    }

    private static bool EvaluateTableProtection(
        DatabaseProvider provider,
        RlsLiveTableState state
    ) =>
        provider switch
        {
            DatabaseProvider.PostgreSql or DatabaseProvider.SqlServer => state.RlsEnabled
                && state.RlsForced
                && state.PolicyCount > 0
                && state.WriteProtected,
            DatabaseProvider.Oracle => state.RlsEnabled
                && state.PolicyCount > 0
                && state.WriteProtected,
            _ => state.RlsEnabled && state.PolicyCount > 0,
        };
}
