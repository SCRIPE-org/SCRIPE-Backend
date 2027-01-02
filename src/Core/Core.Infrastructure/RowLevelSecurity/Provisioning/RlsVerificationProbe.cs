using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity.Provisioning.Verification;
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

        var moduleReports = new List<RlsModuleCoverageReport>(targets.Count);
        var totalRequiredTables = 0;
        var totalProtectedTables = 0;
        RlsRolePostureReport? roleReport = null;
        bool? canaryPassed = runCanary ? true : null;
        var canaryTables = new List<string>();
        // A good result from the shared database must never mask an unsafe isolated database.
        var groups = targets.GroupBy(target =>
            (
                Provider: dbOptions.GetModuleProvider(target.ModuleName),
                Connection: dbOptions.GetConnectionString(target.ModuleName)
            )
        );
        foreach (var group in groups)
        {
            var groupRole = await ProbeRuntimeRolePostureAsync(
                dbOptions,
                group.First().ModuleName,
                group.Key.Provider,
                runCanary,
                errors,
                cancellationToken
            );
            if (roleReport is null || !groupRole.IsRestricted)
            {
                roleReport = groupRole;
            }

            ResolvedRlsTableSpec? populatedCanaryCandidate = null;
            string? populatedCanaryModuleName = null;
            RlsSyntheticCanaryTarget? syntheticCanaryTarget = null;

            foreach (var target in group)
            {
                var moduleOutcome = await RlsModuleCoverageInspector.InspectTargetAsync(
                    _registry,
                    serviceProvider,
                    dbOptions,
                    target,
                    runCanary,
                    needPopulatedCanary: populatedCanaryCandidate is null,
                    needSyntheticCanary: syntheticCanaryTarget is null,
                    errors,
                    _logger,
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

            var (groupPassed, canaryTableName) = runCanary
                ? await ExecuteCanaryAsync(
                    dbOptions,
                    populatedCanaryCandidate,
                    populatedCanaryModuleName,
                    syntheticCanaryTarget,
                    errors,
                    cancellationToken
                )
                : (null, null);

            if (groupPassed == false)
            {
                canaryPassed = false;
            }
            if (canaryTableName is not null)
            {
                canaryTables.Add(canaryTableName);
            }
        }

        if (roleReport is null)
        {
            throw new InvalidOperationException(
                "No database contexts registered for RLS verification."
            );
        }

        var coveragePercent =
            totalRequiredTables == 0
                ? 100.0
                : Math.Round((double)totalProtectedTables * 100.0 / totalRequiredTables, 2);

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
            CanaryTable: canaryTables.Count == 0 ? null : string.Join(", ", canaryTables),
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
                await using var runtimeConn = RlsPolicyProvisioner.CreatePrivilegedConnection(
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
}
