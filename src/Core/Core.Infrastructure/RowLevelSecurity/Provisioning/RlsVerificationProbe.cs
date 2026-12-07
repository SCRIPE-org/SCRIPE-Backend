using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity.Provisioning.Verification;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

/// <summary>
/// Inspects live relational databases (PostgreSQL, SQL Server, Oracle) to verify Row-Level Security
/// policy coverage, <c>FORCE ROW LEVEL SECURITY</c> state, runtime role privilege restrictions,
/// and fail-closed canary query isolation with unset session context.
/// </summary>
public sealed class RlsVerificationProbe
{
    private readonly RlsPolicyRegistry _registry;
    private readonly RlsDbContextRegistry _contextRegistry;
    private readonly IOptions<DatabaseOptions> _databaseOptions;
    private readonly ILogger<RlsVerificationProbe> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RlsVerificationProbe"/> class.
    /// </summary>
    public RlsVerificationProbe(
        RlsPolicyRegistry registry,
        RlsDbContextRegistry contextRegistry,
        IOptions<DatabaseOptions> databaseOptions,
        ILogger<RlsVerificationProbe> logger
    )
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _contextRegistry = contextRegistry
            ?? throw new ArgumentNullException(nameof(contextRegistry));
        _databaseOptions = databaseOptions
            ?? throw new ArgumentNullException(nameof(databaseOptions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Probes runtime role posture, per-module RLS policy coverage, and (when <paramref name="runCanary"/>
    /// is true) executes a fail-closed canary query with unset session context on the runtime connection.
    /// </summary>
    public async Task<RlsVerificationReport> ProbeAsync(
        IServiceProvider serviceProvider,
        string? moduleName,
        string environmentName,
        bool runCanary,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        var dbOptions = _databaseOptions.Value;
        var targets = _contextRegistry.ResolveTargets(moduleName);
        var primaryModule = targets.FirstOrDefault()?.ModuleName ?? "Core";
        var primaryProvider = dbOptions.GetModuleProvider(primaryModule);
        var modeStr = dbOptions.RowLevelSecurity.EnforcementMode.ToString().ToLowerInvariant();
        var commandName = runCanary ? "db rls verify" : "db rls status";
        var errors = new List<string>();

        var roleReport = await ProbeRuntimeRolePostureAsync(
            dbOptions,
            primaryModule,
            primaryProvider,
            runCanary,
            errors,
            cancellationToken
        );

        var moduleReports = new List<RlsModuleCoverageReport>(targets.Count);
        var totalRequiredTables = 0;
        var totalProtectedTables = 0;
        ResolvedRlsTableSpec? populatedCanaryCandidate = null;
        string? populatedCanaryModuleName = null;
        RlsSyntheticCanaryTarget? syntheticCanaryTarget = null;

        foreach (var target in targets)
        {
            var moduleOutcome = await InspectModuleTargetAsync(
                serviceProvider,
                dbOptions,
                target,
                runCanary,
                needPopulatedCanary: populatedCanaryCandidate is null,
                needSyntheticCanary: syntheticCanaryTarget is null,
                errors,
                cancellationToken
            );

            moduleReports.Add(moduleOutcome.Report);
            totalRequiredTables += moduleOutcome.RequiredCount;
            totalProtectedTables += moduleOutcome.ProtectedCount;

            if (moduleOutcome.PopulatedCanary is not null)
            {
                populatedCanaryCandidate = moduleOutcome.PopulatedCanary;
                populatedCanaryModuleName = target.ModuleName;
            }

            syntheticCanaryTarget ??= moduleOutcome.SyntheticCanary;
        }

        var coveragePercent =
            totalRequiredTables == 0
                ? 100.0
                : Math.Round((double)totalProtectedTables * 100.0 / totalRequiredTables, 2);

        var (canaryPassed, canaryTableName) = runCanary
            ? await ExecuteCanaryAsync(
                dbOptions,
                populatedCanaryCandidate,
                populatedCanaryModuleName,
                syntheticCanaryTarget,
                errors,
                cancellationToken
            )
            : (null, null);

        var ok = runCanary
            ? errors.Count == 0
                && roleReport.IsRestricted
                && canaryPassed == true
                && coveragePercent >= 100.0
            : errors.Count == 0;

        return new RlsVerificationReport(
            Ok: ok,
            Command: commandName,
            Environment: environmentName,
            Provider: primaryProvider.ToString(),
            Mode: modeStr,
            Role: roleReport,
            CoveragePercent: coveragePercent,
            CanaryIsolationPassed: canaryPassed,
            CanaryTable: canaryTableName,
            Modules: moduleReports,
            Errors: errors
        );
    }

    private async Task<RlsRolePostureReport> ProbeRuntimeRolePostureAsync(
        DatabaseOptions dbOptions,
        string primaryModule,
        DatabaseProvider primaryProvider,
        bool runCanary,
        List<string> errors,
        CancellationToken cancellationToken
    )
    {
        var runtimeConnStr = dbOptions.GetConnectionString(primaryModule);
        RlsRolePostureReport roleReport;

        if (string.IsNullOrWhiteSpace(runtimeConnStr))
        {
            roleReport = new RlsRolePostureReport(
                "unconfigured",
                primaryProvider.ToString(),
                true,
                true,
                false
            );
            errors.Add("Database:ConnectionString is not configured.");
        }
        else
        {
            try
            {
                await using var runtimeConn = RlsDdlIdentifierHelper.CreatePrivilegedConnection(
                    primaryProvider,
                    runtimeConnStr
                );
                await runtimeConn.OpenAsync(cancellationToken);
                roleReport = await RlsRolePostureProbe.ProbeRuntimeRoleAsync(
                    runtimeConn,
                    primaryProvider,
                    cancellationToken
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to probe runtime database role posture.");
                roleReport = new RlsRolePostureReport(
                    "error",
                    primaryProvider.ToString(),
                    true,
                    true,
                    false
                );
                errors.Add($"Runtime role probe failed: {ex.Message}");
            }
        }

        if (runCanary && !roleReport.IsRestricted)
        {
            errors.Add(
                $"Runtime role '{roleReport.RoleName}' on {roleReport.Provider} is not restricted "
                    + $"(isSuperuser={roleReport.IsSuperuser}, canBypassRls={roleReport.CanBypassRls})."
            );
        }

        return roleReport;
    }

    private async Task<(
        RlsModuleCoverageReport Report,
        int RequiredCount,
        int ProtectedCount,
        ResolvedRlsTableSpec? PopulatedCanary,
        RlsSyntheticCanaryTarget? SyntheticCanary
    )> InspectModuleTargetAsync(
        IServiceProvider serviceProvider,
        DatabaseOptions dbOptions,
        RlsDbContextRegistration target,
        bool runCanary,
        bool needPopulatedCanary,
        bool needSyntheticCanary,
        List<string> errors,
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
            var resolvedTables = _registry.ResolveAllFromModel(dbContext.Model, target.ModuleName);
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

                var hasFullProtection = EvaluateTableProtection(provider, state);
                if (state.RlsForced)
                {
                    forcedCount++;
                }

                if (hasFullProtection)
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
            _logger.LogError(ex, "RLS inspection failed for module '{Module}'.", target.ModuleName);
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

    private async Task<(bool? Passed, string? CanaryTable)> ExecuteCanaryAsync(
        DatabaseOptions dbOptions,
        ResolvedRlsTableSpec? populatedCanaryCandidate,
        string? populatedCanaryModuleName,
        RlsSyntheticCanaryTarget? syntheticCanaryTarget,
        List<string> errors,
        CancellationToken cancellationToken
    )
    {
        if (populatedCanaryCandidate is not null && populatedCanaryModuleName is not null)
        {
            var canaryTableName =
                $"{populatedCanaryCandidate.Schema}.{populatedCanaryCandidate.TableName}";
            var canaryProvider = dbOptions.GetModuleProvider(populatedCanaryModuleName);
            var canaryConnStr = dbOptions.GetConnectionString(populatedCanaryModuleName);

            var (passed, canaryError) = await RlsCanaryIsolationProbe.RunFailClosedCanaryAsync(
                canaryProvider,
                canaryConnStr,
                populatedCanaryCandidate,
                _logger,
                cancellationToken
            );
            if (!passed && !string.IsNullOrWhiteSpace(canaryError))
            {
                errors.Add(canaryError);
            }

            return (passed, canaryTableName);
        }

        if (syntheticCanaryTarget is not null)
        {
            var canaryTableName =
                $"{syntheticCanaryTarget.Schema}.{syntheticCanaryTarget.TableName} (rolled-back synthetic canary)";
            var canaryConnStr = dbOptions.GetConnectionString(syntheticCanaryTarget.ModuleName);

            var (passed, canaryError) =
                await RlsCanaryIsolationProbe.RunRolledBackSyntheticCanaryAsync(
                    syntheticCanaryTarget,
                    canaryConnStr,
                    _logger,
                    cancellationToken
                );
            if (!passed && !string.IsNullOrWhiteSpace(canaryError))
            {
                errors.Add(canaryError);
            }

            return (passed, canaryTableName);
        }

        errors.Add(
            "Canary isolation probe inconclusive: no populated protected tenant table was found and no self-contained canary table (ModuleIdempotencyReceipt / CoreSequenceCounter) is available."
        );
        return (false, null);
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
