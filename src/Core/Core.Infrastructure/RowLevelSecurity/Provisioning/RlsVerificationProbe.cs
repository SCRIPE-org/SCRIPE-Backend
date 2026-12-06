using System.Data;
using System.Data.Common;
using System.Globalization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

/// <summary>
/// Runtime database principal RLS privilege posture report (serialized to camelCase JSON
/// matching <c>RlsRolePosture</c> in <c>scripe db rls</c>).
/// </summary>
public sealed record RlsRolePostureReport(
    string RoleName,
    string Provider,
    bool IsSuperuser,
    bool CanBypassRls,
    bool IsRestricted
);

/// <summary>
/// Per-module live Row-Level Security coverage report (serialized to camelCase JSON
/// matching <c>RlsModuleCoverage</c> in <c>scripe db rls</c>).
/// </summary>
public sealed record RlsModuleCoverageReport(
    string Module,
    string Schema,
    int TotalTables,
    int ProtectedTables,
    int ForcedTables,
    IReadOnlyList<string> MissingPolicies,
    string Status
);

/// <summary>
/// Full structured output of <c>--rls-status</c> and <c>--rls-verify</c> (serialized to camelCase JSON
/// matching <c>RlsHostPayload</c> in <c>scripe-cli/src/commands/db-rls.ts</c>).
/// </summary>
public sealed record RlsVerificationReport(
    bool Ok,
    string Command,
    string Environment,
    string Provider,
    string Mode,
    RlsRolePostureReport Role,
    double CoveragePercent,
    bool? CanaryIsolationPassed,
    string? CanaryTable,
    IReadOnlyList<RlsModuleCoverageReport> Modules,
    IReadOnlyList<string> Errors
);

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
        _contextRegistry =
            contextRegistry ?? throw new ArgumentNullException(nameof(contextRegistry));
        _databaseOptions =
            databaseOptions ?? throw new ArgumentNullException(nameof(databaseOptions));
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

        // 1. Inspect runtime role posture on the application runtime connection
        var runtimeConnStr = dbOptions.GetConnectionString(primaryModule);
        RlsRolePostureReport roleReport;
        if (string.IsNullOrWhiteSpace(runtimeConnStr))
        {
            roleReport = new RlsRolePostureReport(
                RoleName: "unconfigured",
                Provider: primaryProvider.ToString(),
                IsSuperuser: true,
                CanBypassRls: true,
                IsRestricted: false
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
                roleReport = await ProbeRuntimeRoleAsync(
                    runtimeConn,
                    primaryProvider,
                    cancellationToken
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to probe runtime database role posture.");
                roleReport = new RlsRolePostureReport(
                    RoleName: "error",
                    Provider: primaryProvider.ToString(),
                    IsSuperuser: true,
                    CanBypassRls: true,
                    IsRestricted: false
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

        // 2. Inspect live RLS coverage per module
        var moduleReports = new List<RlsModuleCoverageReport>(targets.Count);
        var totalRequiredTables = 0;
        var totalProtectedTables = 0;
        ResolvedRlsTableSpec? populatedCanaryCandidate = null;
        string? populatedCanaryModuleName = null;
        SyntheticCanaryTarget? syntheticCanaryTarget = null;

        foreach (var target in targets)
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
                var schema =
                    resolvedTables.FirstOrDefault()?.Schema
                    ?? dbOptions.GetSchema(target.ModuleName)
                    ?? target.ModuleName.ToLowerInvariant();

                if (string.IsNullOrWhiteSpace(inspectConnStr))
                {
                    var missing = requiredTables.Select(t => $"{t.Schema}.{t.TableName}").ToList();
                    totalRequiredTables += requiredTables.Count;
                    moduleReports.Add(
                        new RlsModuleCoverageReport(
                            Module: target.ModuleName,
                            Schema: schema,
                            TotalTables: requiredTables.Count,
                            ProtectedTables: 0,
                            ForcedTables: 0,
                            MissingPolicies: missing,
                            Status: "error"
                        )
                    );
                    errors.Add($"[{target.ModuleName}] No database connection string configured.");
                    continue;
                }

                await using var inspectConn = RlsPolicyProvisioner.CreatePrivilegedConnection(
                    provider,
                    inspectConnStr
                );
                await inspectConn.OpenAsync(cancellationToken);

                var liveStates = await QueryLiveTableStatesAsync(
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
                    var key = BuildTableLookupKey(table.Schema, table.TableName);
                    if (!liveStates.TryGetValue(key, out var state))
                    {
                        missingPolicies.Add($"{table.Schema}.{table.TableName} (table missing)");
                        continue;
                    }

                    var hasFullProtection = provider switch
                    {
                        DatabaseProvider.PostgreSql =>
                            state.RlsEnabled
                            && state.RlsForced
                            && state.PolicyCount > 0
                            && state.WriteProtected,
                        DatabaseProvider.SqlServer =>
                            state.RlsEnabled
                            && state.RlsForced
                            && state.PolicyCount > 0
                            && state.WriteProtected,
                        DatabaseProvider.Oracle =>
                            state.RlsEnabled
                            && state.PolicyCount > 0
                            && state.WriteProtected,
                        _ => state.RlsEnabled && state.PolicyCount > 0,
                    };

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

                // Prefer a confirmed non-empty StrictTenant (or HybridStrict) table for the fail-closed canary
                // so an empty table can never produce a false-positive pass.
                if (runCanary && populatedCanaryCandidate is null && protectedTablesInModule.Count > 0)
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
                            await HasAtLeastOneTenantRowAsync(
                                inspectConn,
                                provider,
                                candidate,
                                cancellationToken
                            )
                        )
                        {
                            populatedCanaryCandidate = candidate;
                            populatedCanaryModuleName = target.ModuleName;
                            break;
                        }
                    }
                }

                // Capture a zero-FK protected table (ModuleIdempotencyReceipt / CoreSequenceCounter) as a
                // fallback for a self-contained rolled-back canary when all tables are empty (e.g., fresh DB).
                if (runCanary && syntheticCanaryTarget is null && protectedTablesInModule.Count > 0)
                {
                    syntheticCanaryTarget = TryResolveSyntheticCanaryTarget(
                        dbContext.Model,
                        target.ModuleName,
                        provider,
                        protectedTablesInModule
                    );
                }

                totalRequiredTables += requiredTables.Count;
                totalProtectedTables += protectedCount;

                var status =
                    missingPolicies.Count == 0
                        ? "protected"
                        : (protectedCount > 0 ? "partial" : "unprotected");

                moduleReports.Add(
                    new RlsModuleCoverageReport(
                        Module: target.ModuleName,
                        Schema: schema,
                        TotalTables: requiredTables.Count,
                        ProtectedTables: protectedCount,
                        ForcedTables: forcedCount,
                        MissingPolicies: missingPolicies,
                        Status: status
                    )
                );

                if (runCanary && missingPolicies.Count > 0)
                {
                    errors.Add(
                        $"[{target.ModuleName}] {missingPolicies.Count} table(s) missing full RLS protection."
                    );
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RLS inspection failed for module '{Module}'.", target.ModuleName);
                errors.Add($"[{target.ModuleName}] {ex.Message}");
                moduleReports.Add(
                    new RlsModuleCoverageReport(
                        Module: target.ModuleName,
                        Schema: dbOptions.GetSchema(target.ModuleName) ?? target.ModuleName.ToLowerInvariant(),
                        TotalTables: 0,
                        ProtectedTables: 0,
                        ForcedTables: 0,
                        MissingPolicies: [],
                        Status: "error"
                    )
                );
            }
        }

        var coveragePercent =
            totalRequiredTables == 0
                ? 100.0
                : Math.Round((double)totalProtectedTables * 100.0 / totalRequiredTables, 2);

        // 3. Execute fail-closed canary query on runtime connection with unset session context
        bool? canaryPassed = null;
        string? canaryTableName = null;

        if (runCanary)
        {
            if (populatedCanaryCandidate is not null && populatedCanaryModuleName is not null)
            {
                canaryTableName = $"{populatedCanaryCandidate.Schema}.{populatedCanaryCandidate.TableName}";
                var canaryProvider = dbOptions.GetModuleProvider(populatedCanaryModuleName);
                var canaryConnStr = dbOptions.GetConnectionString(populatedCanaryModuleName);

                var (passed, canaryError) = await RunFailClosedCanaryAsync(
                    canaryProvider,
                    canaryConnStr,
                    populatedCanaryCandidate,
                    cancellationToken
                );
                canaryPassed = passed;
                if (!passed && !string.IsNullOrWhiteSpace(canaryError))
                {
                    errors.Add(canaryError);
                }
            }
            else if (syntheticCanaryTarget is not null)
            {
                canaryTableName =
                    $"{syntheticCanaryTarget.Schema}.{syntheticCanaryTarget.TableName} (rolled-back synthetic canary)";
                var canaryConnStr = dbOptions.GetConnectionString(syntheticCanaryTarget.ModuleName);

                var (passed, canaryError) = await RunRolledBackSyntheticCanaryAsync(
                    syntheticCanaryTarget,
                    canaryConnStr,
                    cancellationToken
                );
                canaryPassed = passed;
                if (!passed && !string.IsNullOrWhiteSpace(canaryError))
                {
                    errors.Add(canaryError);
                }
            }
            else
            {
                canaryPassed = false;
                errors.Add(
                    "Canary isolation probe inconclusive: no populated protected tenant table was found and no self-contained canary table (ModuleIdempotencyReceipt / CoreSequenceCounter) is available."
                );
            }
        }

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

    private static async Task<RlsRolePostureReport> ProbeRuntimeRoleAsync(
        DbConnection connection,
        DatabaseProvider provider,
        CancellationToken ct
    )
    {
        switch (provider)
        {
            case DatabaseProvider.PostgreSql:
            {
                const string sql = """
                    /* scripe_rls_ctx */
                    SELECT current_user::text, r.rolsuper, r.rolbypassrls
                    FROM pg_catalog.pg_roles r
                    WHERE r.rolname = current_user;
                    """;

                await using var cmd = connection.CreateCommand();
                cmd.CommandText = sql;
                await using var reader = await cmd.ExecuteReaderAsync(ct);
                if (!await reader.ReadAsync(ct))
                {
                    return new RlsRolePostureReport("unknown", provider.ToString(), true, true, false);
                }

                var roleName = reader.IsDBNull(0) ? "unknown" : reader.GetString(0);
                var isSuper = !reader.IsDBNull(1) && reader.GetBoolean(1);
                var bypass = !reader.IsDBNull(2) && reader.GetBoolean(2);
                return new RlsRolePostureReport(
                    RoleName: roleName,
                    Provider: provider.ToString(),
                    IsSuperuser: isSuper,
                    CanBypassRls: bypass,
                    IsRestricted: !isSuper && !bypass
                );
            }

            case DatabaseProvider.SqlServer:
            {
                const string sql = """
                    /* scripe_rls_ctx */
                    SELECT CAST(SUSER_SNAME() AS nvarchar(256)),
                           CAST(ISNULL(IS_SRVROLEMEMBER('sysadmin'), 0) AS int),
                           CAST(ISNULL(IS_MEMBER('db_owner'), 0) AS int),
                           CAST(ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'ALTER ANY SECURITY POLICY'), 0) AS int);
                    """;

                await using var cmd = connection.CreateCommand();
                cmd.CommandText = sql;
                await using var reader = await cmd.ExecuteReaderAsync(ct);
                if (!await reader.ReadAsync(ct))
                {
                    return new RlsRolePostureReport("unknown", provider.ToString(), true, true, false);
                }

                var roleName = reader.IsDBNull(0) ? "unknown" : reader.GetString(0);
                var isSysAdmin =
                    !reader.IsDBNull(1)
                    && Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture) == 1;
                var isDbOwner =
                    !reader.IsDBNull(2)
                    && Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture) == 1;
                var canAlterPolicy =
                    !reader.IsDBNull(3)
                    && Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture) == 1;
                var canBypass = isSysAdmin || isDbOwner || canAlterPolicy;
                return new RlsRolePostureReport(
                    RoleName: roleName,
                    Provider: provider.ToString(),
                    IsSuperuser: isSysAdmin,
                    CanBypassRls: canBypass,
                    IsRestricted: !canBypass
                );
            }

            case DatabaseProvider.Oracle:
            {
                const string sql = """
                    /* scripe_rls_ctx */
                    SELECT USER,
                           CASE WHEN EXISTS (
                               SELECT 1 FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY'
                           ) THEN 1 ELSE 0 END
                    FROM DUAL
                    """;

                await using var cmd = connection.CreateCommand();
                cmd.CommandText = sql;
                await using var reader = await cmd.ExecuteReaderAsync(ct);
                if (!await reader.ReadAsync(ct))
                {
                    return new RlsRolePostureReport("unknown", provider.ToString(), true, true, false);
                }

                var roleName = reader.IsDBNull(0) ? "unknown" : reader.GetString(0);
                var hasExempt =
                    !reader.IsDBNull(1)
                    && Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture) == 1;
                return new RlsRolePostureReport(
                    RoleName: roleName,
                    Provider: provider.ToString(),
                    IsSuperuser: hasExempt,
                    CanBypassRls: hasExempt,
                    IsRestricted: !hasExempt
                );
            }

            default:
                return new RlsRolePostureReport("unsupported", provider.ToString(), true, true, false);
        }
    }

    private sealed record LiveTableRlsState(
        bool RlsEnabled,
        bool RlsForced,
        int PolicyCount,
        bool WriteProtected,
        string? DiagnosticDetail = null
    );

    private static async Task<Dictionary<string, LiveTableRlsState>> QueryLiveTableStatesAsync(
        DbConnection connection,
        DatabaseProvider provider,
        IReadOnlyList<ResolvedRlsTableSpec> requiredTables,
        CancellationToken ct
    )
    {
        var result = new Dictionary<string, LiveTableRlsState>(StringComparer.OrdinalIgnoreCase);
        if (requiredTables.Count == 0)
        {
            return result;
        }

        switch (provider)
        {
            case DatabaseProvider.PostgreSql:
            {
                var schemas = requiredTables
                    .Select(t => t.Schema)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                const string sql = """
                    /* scripe_rls_ctx */
                    SELECT
                        n.nspname::text AS schema_name,
                        c.relname::text AS table_name,
                        c.relrowsecurity AS rls_enabled,
                        c.relforcerowsecurity AS rls_forced,
                        (
                            SELECT COUNT(*)::int
                            FROM pg_catalog.pg_policy p
                            WHERE p.polrelid = c.oid
                        ) AS policy_count,
                        (
                            SELECT COUNT(*)::int
                            FROM pg_catalog.pg_policy p
                            WHERE p.polrelid = c.oid
                              AND (
                                  (p.polcmd IN ('a', 'w') AND pg_catalog.pg_get_expr(p.polwithcheck, p.polrelid) IS DISTINCT FROM 'true')
                                  OR (p.polcmd = 'd' AND pg_catalog.pg_get_expr(p.polqual, p.polrelid) IS DISTINCT FROM 'true')
                              )
                        ) AS enforcing_write_policy_count
                    FROM pg_catalog.pg_class c
                    INNER JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
                    WHERE c.relkind IN ('r', 'p')
                      AND n.nspname = ANY(@schemas);
                    """;

                await using var cmd = connection.CreateCommand();
                cmd.CommandText = sql;
                var param = cmd.CreateParameter();
                param.ParameterName = "@schemas";
                param.Value = schemas;
                cmd.Parameters.Add(param);

                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    var schema = reader.GetString(0);
                    var table = reader.GetString(1);
                    var enabled = reader.GetBoolean(2);
                    var forced = reader.GetBoolean(3);
                    var policyCount = reader.GetInt32(4);
                    var enforcingWriteCount = reader.GetInt32(5);
                    var writeProtected = enforcingWriteCount >= 3;
                    string? detail = null;
                    if (!enabled || !forced || policyCount == 0 || !writeProtected)
                    {
                        detail =
                            $"rls={enabled}, force={forced}, policies={policyCount}, enforcingWrites={enforcingWriteCount}";
                    }
                    result[BuildTableLookupKey(schema, table)] = new LiveTableRlsState(
                        enabled,
                        forced,
                        policyCount,
                        writeProtected,
                        detail
                    );
                }
                break;
            }

            case DatabaseProvider.SqlServer:
            {
                const string sql = """
                    /* scripe_rls_ctx */
                    SELECT
                        s.name AS schema_name,
                        t.name AS table_name,
                        COUNT(CASE WHEN pol.is_enabled = 1 AND pol.is_schema_bound = 1 THEN sp.security_predicate_id END) AS predicate_count,
                        MAX(CASE WHEN pol.is_enabled = 1 THEN 1 ELSE 0 END) AS policy_enabled,
                        MAX(CASE WHEN pol.is_enabled = 1 AND pol.is_schema_bound = 1 THEN 1 ELSE 0 END) AS schema_bound,
                        COUNT(CASE WHEN pol.is_enabled = 1 AND pol.is_schema_bound = 1 AND sp.predicate_type_desc = N'FILTER' THEN 1 END) AS filter_count,
                        COUNT(CASE WHEN pol.is_enabled = 1 AND pol.is_schema_bound = 1 AND sp.predicate_type_desc = N'BLOCK' THEN 1 END) AS block_count
                    FROM sys.tables t
                    INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
                    LEFT JOIN sys.security_predicates sp ON sp.target_object_id = t.object_id
                    LEFT JOIN sys.security_policies pol ON pol.object_id = sp.object_id
                    GROUP BY s.name, t.name;
                    """;

                await using var cmd = connection.CreateCommand();
                cmd.CommandText = sql;
                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    var schema = reader.GetString(0);
                    var table = reader.GetString(1);
                    var predCount = Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
                    var enabled = Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture) == 1;
                    var schemaBound = Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture) == 1;
                    var filterCount = Convert.ToInt32(reader.GetValue(5), CultureInfo.InvariantCulture);
                    var blockCount = Convert.ToInt32(reader.GetValue(6), CultureInfo.InvariantCulture);
                    var writeProtected = schemaBound && blockCount >= 4;
                    var rlsEnabled = enabled && filterCount > 0;
                    var rlsForced = rlsEnabled && writeProtected;
                    string? detail = null;
                    if (!rlsEnabled || !rlsForced)
                    {
                        detail =
                            $"enabled={enabled}, schemaBound={schemaBound}, filters={filterCount}, blocks={blockCount}";
                    }
                    result[BuildTableLookupKey(schema, table)] = new LiveTableRlsState(
                        RlsEnabled: rlsEnabled,
                        RlsForced: rlsForced,
                        PolicyCount: predCount,
                        WriteProtected: writeProtected,
                        DiagnosticDetail: detail
                    );
                }
                break;
            }

            case DatabaseProvider.Oracle:
            {
                const string sql = """
                    /* scripe_rls_ctx */
                    SELECT
                        t.OWNER AS schema_name,
                        t.TABLE_NAME AS table_name,
                        COUNT(p.POLICY_NAME) AS policy_count,
                        COUNT(
                            CASE
                                WHEN (p.INS = 'YES' OR p.UPD = 'YES' OR p.DEL = 'YES')
                                 AND p.POLICY_NAME NOT LIKE 'RLS_PA_%'
                                 AND p.FUNCTION NOT LIKE 'F_RLA_%'
                                 AND NOT EXISTS (
                                     SELECT 1
                                     FROM ALL_SOURCE src
                                     WHERE src.OWNER = p.PF_OWNER
                                       AND src.NAME = p.FUNCTION
                                       AND src.TYPE = 'FUNCTION'
                                       AND REGEXP_LIKE(src.TEXT, 'RETURN\s+''\s*1\s*=\s*1\s*''\s*;', 'i')
                                 )
                                THEN 1
                            END
                        ) AS enforcing_write_policy_count
                    FROM ALL_TABLES t
                    LEFT JOIN ALL_POLICIES p
                      ON p.OBJECT_OWNER = t.OWNER
                     AND p.OBJECT_NAME = t.TABLE_NAME
                     AND p.ENABLE = 'YES'
                    GROUP BY t.OWNER, t.TABLE_NAME
                    """;

                await using var cmd = connection.CreateCommand();
                cmd.CommandText = sql;
                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    var schema = reader.GetString(0);
                    var table = reader.GetString(1);
                    var count = Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
                    var enforcingWrites = Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture);
                    var writeProtected = enforcingWrites > 0;
                    var rlsEnabled = count > 0;
                    var rlsForced = rlsEnabled && writeProtected;
                    string? detail = null;
                    if (!rlsForced)
                    {
                        detail =
                            $"policies={count}, enforcingWritePolicies={enforcingWrites} (audit allow-all '1 = 1' or missing write VPD policy)";
                    }
                    result[BuildTableLookupKey(schema, table)] = new LiveTableRlsState(
                        RlsEnabled: rlsEnabled,
                        RlsForced: rlsForced,
                        PolicyCount: count,
                        WriteProtected: writeProtected,
                        DiagnosticDetail: detail
                    );
                }
                break;
            }
        }

        return result;
    }

    private sealed record SyntheticCanaryTarget(
        string ModuleName,
        DatabaseProvider Provider,
        string Schema,
        string TableName,
        bool IsSequenceCounter,
        IReadOnlyDictionary<string, string> Columns
    );

    private static async Task<bool> HasAtLeastOneTenantRowAsync(
        DbConnection inspectConn,
        DatabaseProvider provider,
        ResolvedRlsTableSpec table,
        CancellationToken ct
    )
    {
        try
        {
            await using var tx = await inspectConn.BeginTransactionAsync(ct);

            // Stamp audited HealthCheck bypass so even non-superuser migrator roles (e.g., scripe_migrator)
            // can verify whether the table contains real tenant-owned rows under FORCE ROW LEVEL SECURITY.
            await RlsProviderSqlAdapter.ApplyContextAsync(
                inspectConn,
                tx,
                provider,
                new RlsSessionContextSnapshot(
                    EffectiveTenantId: null,
                    HomeTenantId: null,
                    AllowedTenantIds: Array.Empty<Guid>(),
                    IsPlatformScope: true,
                    ElevationReason: RlsElevationReason.HealthCheck
                ),
                ct
            );

            var whereClause =
                table.IsTenantColumnNullable && !string.IsNullOrWhiteSpace(table.TenantColumnName)
                    ? provider switch
                    {
                        DatabaseProvider.PostgreSql =>
                            $" WHERE {RlsPolicyProvisioner.QuotePg(table.TenantColumnName)} IS NOT NULL",
                        DatabaseProvider.SqlServer =>
                            $" WHERE {RlsPolicyProvisioner.QuoteSqlServer(table.TenantColumnName)} IS NOT NULL",
                        DatabaseProvider.Oracle =>
                            $" WHERE {RlsPolicyProvisioner.QuoteOracle(table.TenantColumnName)} IS NOT NULL",
                        _ => string.Empty,
                    }
                    : string.Empty;

            var probeSql = provider switch
            {
                DatabaseProvider.PostgreSql =>
                    $"/* scripe_rls_ctx */ SELECT 1 FROM {RlsPolicyProvisioner.QuotePg(table.Schema)}.{RlsPolicyProvisioner.QuotePg(table.TableName)}{whereClause} LIMIT 1;",
                DatabaseProvider.SqlServer =>
                    $"/* scripe_rls_ctx */ SELECT TOP 1 1 FROM {RlsPolicyProvisioner.QuoteSqlServer(table.Schema)}.{RlsPolicyProvisioner.QuoteSqlServer(table.TableName)}{whereClause};",
                DatabaseProvider.Oracle =>
                    $"/* scripe_rls_ctx */ SELECT 1 FROM {RlsPolicyProvisioner.QuoteOracle(table.Schema)}.{RlsPolicyProvisioner.QuoteOracle(table.TableName)}{(string.IsNullOrEmpty(whereClause) ? " WHERE ROWNUM = 1" : whereClause + " AND ROWNUM = 1")}",
                _ => throw new NotSupportedException($"Unsupported provider '{provider}'."),
            };

            await using var cmd = inspectConn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandType = CommandType.Text;
            cmd.CommandText = probeSql;

            var scalar = await cmd.ExecuteScalarAsync(ct);
            await tx.RollbackAsync(ct);
            await RlsProviderSqlAdapter.ClearContextAsync(inspectConn, provider, ct);

            return scalar is not null && scalar is not DBNull;
        }
        catch
        {
            return false;
        }
    }

    private static SyntheticCanaryTarget? TryResolveSyntheticCanaryTarget(
        IModel model,
        string moduleName,
        DatabaseProvider provider,
        IReadOnlyList<ResolvedRlsTableSpec> protectedTables
    )
    {
        foreach (var candidateClr in new[] { typeof(CoreSequenceCounter), typeof(ModuleIdempotencyReceipt) })
        {
            var matched = protectedTables.FirstOrDefault(t =>
                string.Equals(t.Spec.EntityClrName, candidateClr.Name, StringComparison.Ordinal)
            );
            if (matched is null)
            {
                continue;
            }

            var entityType = model.FindEntityType(candidateClr);
            if (entityType is null)
            {
                continue;
            }

            var storeObject = StoreObjectIdentifier.Table(matched.TableName, matched.Schema);
            var columns = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var prop in entityType.GetProperties())
            {
                var colName = prop.GetColumnName(storeObject);
                if (!string.IsNullOrWhiteSpace(colName))
                {
                    columns[prop.Name] = colName;
                }
            }

            if (columns.ContainsKey("Id") && columns.ContainsKey("TenantId"))
            {
                return new SyntheticCanaryTarget(
                    ModuleName: moduleName,
                    Provider: provider,
                    Schema: matched.Schema,
                    TableName: matched.TableName,
                    IsSequenceCounter: candidateClr == typeof(CoreSequenceCounter),
                    Columns: columns
                );
            }
        }

        return null;
    }

    private async Task<(bool Passed, string? Error)> RunFailClosedCanaryAsync(
        DatabaseProvider provider,
        string runtimeConnectionString,
        ResolvedRlsTableSpec canaryTable,
        CancellationToken ct
    )
    {
        try
        {
            await using var conn = RlsPolicyProvisioner.CreatePrivilegedConnection(
                provider,
                runtimeConnectionString
            );
            await conn.OpenAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            // Explicitly stamp an EMPTY / fail-closed session context (no tenant, no platform scope, no bypass)
            await RlsProviderSqlAdapter.ApplyContextAsync(
                conn,
                tx,
                provider,
                RlsSessionContextSnapshot.Empty,
                ct
            );

            var whereClause =
                canaryTable.IsTenantColumnNullable
                && !string.IsNullOrWhiteSpace(canaryTable.TenantColumnName)
                    ? provider switch
                    {
                        DatabaseProvider.PostgreSql =>
                            $" WHERE {RlsPolicyProvisioner.QuotePg(canaryTable.TenantColumnName)} IS NOT NULL",
                        DatabaseProvider.SqlServer =>
                            $" WHERE {RlsPolicyProvisioner.QuoteSqlServer(canaryTable.TenantColumnName)} IS NOT NULL",
                        DatabaseProvider.Oracle =>
                            $" WHERE {RlsPolicyProvisioner.QuoteOracle(canaryTable.TenantColumnName)} IS NOT NULL",
                        _ => string.Empty,
                    }
                    : string.Empty;

            var countSql = provider switch
            {
                DatabaseProvider.PostgreSql =>
                    $"SELECT COUNT(*) FROM {RlsPolicyProvisioner.QuotePg(canaryTable.Schema)}.{RlsPolicyProvisioner.QuotePg(canaryTable.TableName)}{whereClause};",
                DatabaseProvider.SqlServer =>
                    $"SELECT COUNT(*) FROM {RlsPolicyProvisioner.QuoteSqlServer(canaryTable.Schema)}.{RlsPolicyProvisioner.QuoteSqlServer(canaryTable.TableName)}{whereClause};",
                DatabaseProvider.Oracle =>
                    $"SELECT COUNT(*) FROM {RlsPolicyProvisioner.QuoteOracle(canaryTable.Schema)}.{RlsPolicyProvisioner.QuoteOracle(canaryTable.TableName)}{whereClause}",
                _ => throw new NotSupportedException($"Unsupported provider '{provider}'."),
            };

            await using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandType = CommandType.Text;
            cmd.CommandText = countSql;

            var scalar = await cmd.ExecuteScalarAsync(ct);
            var rowCount = scalar is null or DBNull
                ? 0L
                : Convert.ToInt64(scalar, CultureInfo.InvariantCulture);

            await tx.RollbackAsync(ct);
            await RlsProviderSqlAdapter.ClearContextAsync(conn, provider, ct);

            if (rowCount != 0)
            {
                return (
                    false,
                    $"FAIL-CLOSED CANARY VIOLATION: Query against populated table '{canaryTable.Schema}.{canaryTable.TableName}' with unset RLS session context returned {rowCount} row(s) instead of 0."
                );
            }

            return (true, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Canary fail-closed probe failed against '{Schema}.{Table}'.",
                canaryTable.Schema,
                canaryTable.TableName
            );
            return (
                false,
                $"Canary isolation query failed on '{canaryTable.Schema}.{canaryTable.TableName}': {ex.Message}"
            );
        }
    }

    private async Task<(bool Passed, string? Error)> RunRolledBackSyntheticCanaryAsync(
        SyntheticCanaryTarget target,
        string runtimeConnectionString,
        CancellationToken ct
    )
    {
        try
        {
            await using var conn = RlsPolicyProvisioner.CreatePrivilegedConnection(
                target.Provider,
                runtimeConnectionString
            );
            await conn.OpenAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            var tenantA = Guid.NewGuid();
            var tenantB = Guid.NewGuid();
            var rowId = Guid.NewGuid();

            // 1. Stamp Tenant A and insert a temporary canary row inside a rolled-back transaction
            await RlsProviderSqlAdapter.ApplyContextAsync(
                conn,
                tx,
                target.Provider,
                new RlsSessionContextSnapshot(
                    EffectiveTenantId: tenantA,
                    HomeTenantId: tenantA,
                    AllowedTenantIds: Array.Empty<Guid>(),
                    IsPlatformScope: false,
                    ElevationReason: RlsElevationReason.None
                ),
                ct
            );

            await InsertSyntheticCanaryRowAsync(conn, tx, target, rowId, tenantA, ct);

            var ownerCount = await CountSyntheticCanaryRowAsync(conn, tx, target, rowId, ct);
            if (ownerCount != 1)
            {
                await tx.RollbackAsync(ct);
                await RlsProviderSqlAdapter.ClearContextAsync(conn, target.Provider, ct);
                return (
                    false,
                    $"Synthetic rolled-back canary on '{target.Schema}.{target.TableName}' expected 1 visible row for owner tenant, got {ownerCount}."
                );
            }

            // 2. Switch to EMPTY (fail-closed) session context in the SAME transaction — MUST see 0 rows
            await RlsProviderSqlAdapter.ApplyContextAsync(
                conn,
                tx,
                target.Provider,
                RlsSessionContextSnapshot.Empty,
                ct
            );
            var emptyCount = await CountSyntheticCanaryRowAsync(conn, tx, target, rowId, ct);

            // 3. Switch to Tenant B in the SAME transaction — MUST see 0 rows
            await RlsProviderSqlAdapter.ApplyContextAsync(
                conn,
                tx,
                target.Provider,
                new RlsSessionContextSnapshot(
                    EffectiveTenantId: tenantB,
                    HomeTenantId: tenantB,
                    AllowedTenantIds: Array.Empty<Guid>(),
                    IsPlatformScope: false,
                    ElevationReason: RlsElevationReason.None
                ),
                ct
            );
            var foreignCount = await CountSyntheticCanaryRowAsync(conn, tx, target, rowId, ct);

            await tx.RollbackAsync(ct);
            await RlsProviderSqlAdapter.ClearContextAsync(conn, target.Provider, ct);

            if (emptyCount != 0 || foreignCount != 0)
            {
                return (
                    false,
                    $"FAIL-CLOSED SYNTHETIC CANARY VIOLATION on '{target.Schema}.{target.TableName}': emptyContextCount={emptyCount}, foreignTenantCount={foreignCount} (expected 0/0)."
                );
            }

            return (true, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Synthetic rolled-back canary probe failed on '{Schema}.{Table}'.",
                target.Schema,
                target.TableName
            );
            return (
                false,
                $"Synthetic rolled-back canary failed on '{target.Schema}.{target.TableName}': {ex.Message}"
            );
        }
    }

    private static async Task InsertSyntheticCanaryRowAsync(
        DbConnection conn,
        DbTransaction tx,
        SyntheticCanaryTarget target,
        Guid rowId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var fullTable = QuoteFullTable(target.Provider, target.Schema, target.TableName);
        var pPrefix = target.Provider == DatabaseProvider.Oracle ? ":" : "@";
        var nowUtc = DateTime.UtcNow;

        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandType = CommandType.Text;
        EnableOracleBindByNameIfNeeded(cmd, target.Provider);

        if (target.IsSequenceCounter)
        {
            var cId = QuoteCol(target.Provider, target.Columns["Id"]);
            var cTid = QuoteCol(target.Provider, target.Columns["TenantId"]);
            var cSeq = QuoteCol(target.Provider, target.Columns["SequenceKey"]);
            var cPer = QuoteCol(target.Provider, target.Columns["PeriodKey"]);
            var cLast = QuoteCol(target.Provider, target.Columns["LastNumber"]);
            var cUpd = QuoteCol(target.Provider, target.Columns["UpdatedAtUtc"]);

            cmd.CommandText =
                $"INSERT INTO {fullTable} ({cId}, {cTid}, {cSeq}, {cPer}, {cLast}, {cUpd}) "
                + $"VALUES ({pPrefix}id, {pPrefix}tid, {pPrefix}seq, {pPrefix}per, {pPrefix}last, {pPrefix}upd)";

            AddCanaryGuidParam(cmd, target.Provider, "id", rowId);
            AddCanaryGuidParam(cmd, target.Provider, "tid", tenantId);
            AddCanaryParam(cmd, target.Provider, "seq", $"RLS_CANARY_{rowId:N}");
            AddCanaryParam(cmd, target.Provider, "per", "CANARY");
            AddCanaryParam(cmd, target.Provider, "last", 1L);
            AddCanaryParam(cmd, target.Provider, "upd", nowUtc);
        }
        else
        {
            var cId = QuoteCol(target.Provider, target.Columns["Id"]);
            var cTid = QuoteCol(target.Provider, target.Columns["TenantId"]);
            var cActor = QuoteCol(target.Provider, target.Columns["ActorKey"]);
            var cOp = QuoteCol(target.Provider, target.Columns["Operation"]);
            var cKey = QuoteCol(target.Provider, target.Columns["KeyHash"]);
            var cPay = QuoteCol(target.Provider, target.Columns["PayloadHash"]);
            var cStat = QuoteCol(target.Provider, target.Columns["Status"]);
            var cEnc = QuoteCol(target.Provider, target.Columns["IsEncrypted"]);
            var cCreated = QuoteCol(target.Provider, target.Columns["CreatedAtUtc"]);
            var cExpires = QuoteCol(target.Provider, target.Columns["ExpiresAtUtc"]);

            cmd.CommandText =
                $"INSERT INTO {fullTable} ({cId}, {cTid}, {cActor}, {cOp}, {cKey}, {cPay}, {cStat}, {cEnc}, {cCreated}, {cExpires}) "
                + $"VALUES ({pPrefix}id, {pPrefix}tid, {pPrefix}actor, {pPrefix}op, {pPrefix}keyh, {pPrefix}payh, {pPrefix}stat, {pPrefix}enc, {pPrefix}created, {pPrefix}expires)";

            AddCanaryGuidParam(cmd, target.Provider, "id", rowId);
            AddCanaryGuidParam(cmd, target.Provider, "tid", tenantId);
            AddCanaryParam(cmd, target.Provider, "actor", "rls-canary");
            AddCanaryParam(cmd, target.Provider, "op", "RlsCanaryProbe");
            AddCanaryParam(cmd, target.Provider, "keyh", rowId.ToString("N"));
            AddCanaryParam(cmd, target.Provider, "payh", rowId.ToString("N"));
            AddCanaryParam(cmd, target.Provider, "stat", (short)IdempotencyReceiptStatus.Completed);
            AddCanaryParam(cmd, target.Provider, "enc", target.Provider == DatabaseProvider.Oracle ? 0 : false);
            AddCanaryParam(cmd, target.Provider, "created", nowUtc);
            AddCanaryParam(cmd, target.Provider, "expires", nowUtc.AddMinutes(5));
        }

        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<long> CountSyntheticCanaryRowAsync(
        DbConnection conn,
        DbTransaction tx,
        SyntheticCanaryTarget target,
        Guid rowId,
        CancellationToken ct
    )
    {
        var fullTable = QuoteFullTable(target.Provider, target.Schema, target.TableName);
        var cId = QuoteCol(target.Provider, target.Columns["Id"]);
        var pPrefix = target.Provider == DatabaseProvider.Oracle ? ":" : "@";

        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandType = CommandType.Text;
        EnableOracleBindByNameIfNeeded(cmd, target.Provider);
        cmd.CommandText = $"SELECT COUNT(*) FROM {fullTable} WHERE {cId} = {pPrefix}id";
        AddCanaryGuidParam(cmd, target.Provider, "id", rowId);

        var scalar = await cmd.ExecuteScalarAsync(ct);
        return scalar is null or DBNull
            ? 0L
            : Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
    }

    private static string QuoteFullTable(DatabaseProvider provider, string schema, string table) =>
        provider switch
        {
            DatabaseProvider.PostgreSql =>
                $"{RlsPolicyProvisioner.QuotePg(schema)}.{RlsPolicyProvisioner.QuotePg(table)}",
            DatabaseProvider.SqlServer =>
                $"{RlsPolicyProvisioner.QuoteSqlServer(schema)}.{RlsPolicyProvisioner.QuoteSqlServer(table)}",
            DatabaseProvider.Oracle =>
                $"{RlsPolicyProvisioner.QuoteOracle(schema)}.{RlsPolicyProvisioner.QuoteOracle(table)}",
            _ => throw new NotSupportedException($"Unsupported provider '{provider}'."),
        };

    private static string QuoteCol(DatabaseProvider provider, string col) =>
        provider switch
        {
            DatabaseProvider.PostgreSql => RlsPolicyProvisioner.QuotePg(col),
            DatabaseProvider.SqlServer => RlsPolicyProvisioner.QuoteSqlServer(col),
            DatabaseProvider.Oracle => RlsPolicyProvisioner.QuoteOracle(col),
            _ => throw new NotSupportedException($"Unsupported provider '{provider}'."),
        };

    private static void AddCanaryGuidParam(
        DbCommand cmd,
        DatabaseProvider provider,
        string name,
        Guid value
    )
    {
        var p = cmd.CreateParameter();
        p.ParameterName = provider == DatabaseProvider.Oracle ? name : "@" + name;
        p.Value = provider == DatabaseProvider.Oracle ? value.ToByteArray() : value;
        cmd.Parameters.Add(p);
    }

    private static void AddCanaryParam(
        DbCommand cmd,
        DatabaseProvider provider,
        string name,
        object value
    )
    {
        var p = cmd.CreateParameter();
        p.ParameterName = provider == DatabaseProvider.Oracle ? name : "@" + name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }

    private static void EnableOracleBindByNameIfNeeded(DbCommand cmd, DatabaseProvider provider)
    {
        if (provider != DatabaseProvider.Oracle)
            return;

        var prop = cmd.GetType().GetProperty("BindByName");
        if (prop is not null && prop.CanWrite && prop.PropertyType == typeof(bool))
        {
            prop.SetValue(cmd, true);
        }
    }

    private static string BuildTableLookupKey(string schema, string table) =>
        $"{schema.Trim()}.{table.Trim()}";
}
