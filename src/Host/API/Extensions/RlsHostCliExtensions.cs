using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity.Provisioning;
using Microsoft.Extensions.Options;

namespace API.Extensions;

/// <summary>
/// Host CLI execution modes for Multi-Database Row-Level Security (RLS) management invoked by
/// <c>scripe db rls status|apply|verify|setup-dev-role</c>:
/// <list type="bullet">
///   <item><c>--rls-status</c> — inspects runtime role posture and live RLS policy coverage</item>
///   <item><c>--rls-apply</c> — applies (or dry-run previews) idempotent RLS DDL across modules</item>
///   <item><c>--rls-verify</c> — verifies runtime role, 100% policy coverage, and fail-closed canary isolation</item>
///   <item><c>--rls-setup-dev-role</c> — provisions local development <c>scripe_app</c> &amp; <c>scripe_migrator</c> roles</item>
/// </list>
/// </summary>
public static class RlsHostCliExtensions
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Detects and executes any <c>--rls-*</c> CLI mode prior to HTTP server startup.
    /// Returns <c>true</c> if a CLI RLS command was handled (caller should exit immediately).
    /// </summary>
    public static async Task<bool> ExecuteCliRlsModeAsync(this WebApplication app, string[] args)
    {
        var isStatus = HasFlag(args, "--rls-status");
        var isApply = HasFlag(args, "--rls-apply");
        var isVerify = HasFlag(args, "--rls-verify");
        var isSetupDevRole = HasFlag(args, "--rls-setup-dev-role");

        if (!isStatus && !isApply && !isVerify && !isSetupDevRole)
        {
            return false;
        }

        var jsonOutput = HasFlag(args, "--json");
        var dryRun = HasFlag(args, "--dry-run");
        var confirm = HasFlag(args, "--confirm");
        var allFlag = HasFlag(args, "--all");
        var moduleArg = allFlag ? null : GetArgValue(args, "--module");
        var envArg = GetArgValue(args, "--env");
        var modeArg = GetArgValue(args, "--mode");
        var environmentName = string.IsNullOrWhiteSpace(envArg)
            ? app.Environment.EnvironmentName
            : envArg;
        var isProduction =
            app.Environment.IsProduction()
            || IsProductionEnvironment(app.Environment.EnvironmentName)
            || IsProductionEnvironment(environmentName);
        var effectiveEnvironmentName =
            app.Environment.IsProduction()
            || IsProductionEnvironment(app.Environment.EnvironmentName)
                ? app.Environment.EnvironmentName
                : environmentName;

        try
        {
            var moduleCount = args.Count(a =>
                a.Equals("--module", StringComparison.OrdinalIgnoreCase)
                || a.StartsWith("--module=", StringComparison.OrdinalIgnoreCase)
            );
            if (
                moduleCount > 1
                || (moduleCount == 1 && (allFlag || string.IsNullOrWhiteSpace(moduleArg)))
            )
            {
                throw new InvalidOperationException("Specify one --module name or --all.");
            }

            if (isStatus || isVerify)
            {
                var probe = app.Services.GetRequiredService<RlsVerificationProbe>();
                var report = await probe.ProbeAsync(
                    app.Services,
                    moduleArg,
                    effectiveEnvironmentName,
                    runCanary: isVerify
                );

                if (jsonOutput)
                {
                    Console.WriteLine(JsonSerializer.Serialize(report, JsonOptions));
                }
                else
                {
                    PrintVerificationReport(report);
                }

                Environment.ExitCode = report.Ok ? 0 : 1;
                await app.DisposeAsync();
                return true;
            }

            if (isApply)
            {
                if (isProduction && !dryRun && !confirm)
                {
                    var blocked = new
                    {
                        ok = false,
                        command = "db rls apply",
                        environment = effectiveEnvironmentName,
                        errors = new[]
                        {
                            "Refusing to apply RLS DDL in Production without explicit --confirm flag (or use --dry-run to preview).",
                        },
                    };
                    if (jsonOutput)
                    {
                        Console.WriteLine(JsonSerializer.Serialize(blocked, JsonOptions));
                    }
                    else
                    {
                        Console.Error.WriteLine(blocked.errors[0]);
                    }

                    Environment.ExitCode = 1;
                    await app.DisposeAsync();
                    return true;
                }

                var dbOpts = app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value;
                var effectiveMode = ParseModeOrDefault(
                    modeArg,
                    dbOpts.RowLevelSecurity.EnforcementMode
                );

                var provisioner = app.Services.GetRequiredService<IRlsPolicyProvisioner>();
                var result = await provisioner.ApplyAsync(
                    app.Services,
                    moduleArg,
                    effectiveMode,
                    effectiveEnvironmentName,
                    dryRun: dryRun
                );

                if (jsonOutput)
                {
                    Console.WriteLine(JsonSerializer.Serialize(result, JsonOptions));
                }
                else
                {
                    PrintApplyResult(result);
                }

                Environment.ExitCode = result.Ok ? 0 : 1;
                await app.DisposeAsync();
                return true;
            }

            if (isSetupDevRole)
            {
                if (isProduction)
                {
                    var blocked = new
                    {
                        ok = false,
                        command = "db rls setup-dev-role",
                        environment = effectiveEnvironmentName,
                        errors = new[]
                        {
                            "Refusing to run dev-role provisioning in Production. Provision production roles via infrastructure-as-code / DBA runbook.",
                        },
                    };
                    if (jsonOutput)
                    {
                        Console.WriteLine(JsonSerializer.Serialize(blocked, JsonOptions));
                    }
                    else
                    {
                        Console.Error.WriteLine(blocked.errors[0]);
                    }

                    Environment.ExitCode = 1;
                    await app.DisposeAsync();
                    return true;
                }

                var appRole = GetArgValue(args, "--app-role") ?? "scripe_app";
                var migratorRole = GetArgValue(args, "--migrator-role") ?? "scripe_migrator";
                var grantsOnly = HasFlag(args, "--grants-only");
                var appPwd = GetArgValue(args, "--app-password")
                    ?? Environment.GetEnvironmentVariable("SCRIPE_DEV_APP_DB_PASSWORD");
                var migratorPwd = GetArgValue(args, "--migrator-password")
                    ?? Environment.GetEnvironmentVariable("SCRIPE_DEV_MIGRATOR_DB_PASSWORD");

                var provisioner = app.Services.GetRequiredService<IRlsPolicyProvisioner>();
                var result = await provisioner.SetupDevRoleAsync(
                    effectiveEnvironmentName,
                    dryRun: dryRun,
                    appRoleName: appRole,
                    migratorRoleName: migratorRole,
                    appRolePassword: appPwd,
                    migratorRolePassword: migratorPwd,
                    grantsOnly: grantsOnly,
                    moduleName: moduleArg
                );

                if (jsonOutput)
                {
                    Console.WriteLine(JsonSerializer.Serialize(result, JsonOptions));
                }
                else
                {
                    PrintDevRoleResult(result);
                }

                Environment.ExitCode = result.Ok ? 0 : 1;
                await app.DisposeAsync();
                return true;
            }
        }
        catch (Exception ex)
        {
            if (jsonOutput)
            {
                var errorPayload = new
                {
                    ok = false,
                    command = isVerify ? "db rls verify"
                    : isStatus ? "db rls status"
                    : isApply ? "db rls apply"
                    : "db rls setup-dev-role",
                    environment = effectiveEnvironmentName,
                    errors = new[] { ex.Message },
                };
                Console.WriteLine(JsonSerializer.Serialize(errorPayload, JsonOptions));
            }
            else
            {
                Console.Error.WriteLine($"[RLS CLI ERROR] {ex.Message}");
            }

            Environment.ExitCode = 1;
            await app.DisposeAsync();
            return true;
        }

        return false;
    }

    private static RlsEnforcementMode ParseModeOrDefault(
        string? modeArg,
        RlsEnforcementMode fallback
    )
    {
        if (string.IsNullOrWhiteSpace(modeArg))
            return fallback;

        if (Enum.TryParse<RlsEnforcementMode>(modeArg.Trim(), ignoreCase: true, out var parsed))
            return parsed;

        throw new ArgumentException(
            $"Invalid --mode value '{modeArg}'. Allowed values: off, audit, enforce."
        );
    }

    private static bool IsProductionEnvironment(string environmentName) =>
        environmentName.Equals("Production", StringComparison.OrdinalIgnoreCase)
        || environmentName.Equals("Prod", StringComparison.OrdinalIgnoreCase);

    private static bool HasFlag(string[] args, string flag) =>
        args.Any(a => a.Equals(flag, StringComparison.OrdinalIgnoreCase));

    private static string? GetArgValue(string[] args, string name)
    {
        var prefix = name + "=";
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return args[i][prefix.Length..];
            }

            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                var next = args[i + 1];
                if (!next.StartsWith("--", StringComparison.Ordinal))
                {
                    return next;
                }
            }
        }

        return null;
    }

    private static void PrintVerificationReport(RlsVerificationReport report)
    {
        Console.WriteLine(
            $"SCRIPE RLS {report.Command.ToUpperInvariant()} — Env={report.Environment}, Provider={report.Provider}, Mode={report.Mode}"
        );
        Console.WriteLine(
            $"  Runtime Role : {report.Role.RoleName} (superuser={report.Role.IsSuperuser}, bypassRls={report.Role.CanBypassRls}, restricted={report.Role.IsRestricted})"
        );
        Console.WriteLine($"  Coverage     : {report.CoveragePercent:F2}%");
        if (report.CanaryIsolationPassed.HasValue)
        {
            Console.WriteLine(
                $"  Canary Probe : {(report.CanaryIsolationPassed.Value ? "PASS" : "FAIL")} ({report.CanaryTable ?? "none"})"
            );
        }

        foreach (var mod in report.Modules)
        {
            Console.WriteLine(
                $"  [{mod.Status.ToUpperInvariant(), -11}] {mod.Module, -20} schema={mod.Schema, -18} protected={mod.ProtectedTables}/{mod.TotalTables} forced={mod.ForcedTables}"
            );
            foreach (var missing in mod.MissingPolicies)
            {
                Console.WriteLine($"      missing: {missing}");
            }
        }

        if (report.Errors.Count > 0)
        {
            Console.Error.WriteLine("Errors:");
            foreach (var err in report.Errors)
            {
                Console.Error.WriteLine($"  - {err}");
            }
        }
    }

    private static void PrintApplyResult(RlsApplyResult result)
    {
        Console.WriteLine(
            $"SCRIPE RLS APPLY ({(result.DryRun ? "DRY-RUN" : "LIVE")}) — Env={result.Environment}, Provider={result.Provider}, Mode={result.Mode}, Ok={result.Ok}"
        );
        Console.WriteLine($"  Bootstrap statements : {result.BootstrapStatementCount}");
        foreach (var mod in result.Modules)
        {
            Console.WriteLine(
                $"  [{(mod.Succeeded ? "OK" : "FAIL"), -4}] {mod.ModuleName, -20} schema={mod.Schema, -18} protected={mod.ProtectedTables}/{mod.TotalTables} statements={mod.StatementCount}"
            );
            if (!string.IsNullOrWhiteSpace(mod.Error))
            {
                Console.Error.WriteLine($"      error: {mod.Error}");
            }
        }

        if (result.DryRun)
        {
            Console.WriteLine();
            Console.WriteLine("-- ═══ BOOTSTRAP DDL ═══");
            foreach (var stmt in result.BootstrapStatements)
            {
                Console.WriteLine($"-- [{stmt.Category}] {stmt.TargetObject}: {stmt.Description}");
                Console.WriteLine(stmt.Sql);
            }

            foreach (var mod in result.Modules)
            {
                Console.WriteLine($"-- ═══ MODULE: {mod.ModuleName} ({mod.Schema}) ═══");
                foreach (var stmt in mod.Statements)
                {
                    Console.WriteLine(
                        $"-- [{stmt.Category}] {stmt.TargetObject}: {stmt.Description}"
                    );
                    Console.WriteLine(stmt.Sql);
                }
            }
        }
    }

    private static void PrintDevRoleResult(RlsDevRoleSetupResult result)
    {
        Console.WriteLine(
            $"SCRIPE RLS SETUP-DEV-ROLE ({(result.DryRun ? "DRY-RUN" : "LIVE")}) — Env={result.Environment}, Provider={result.Provider}, Ok={result.Ok}"
        );
        Console.WriteLine(
            $"  Runtime Role : {result.RuntimeRoleName} | Migrator Role : {result.MigratorRoleName}"
        );

        if (result.DryRun)
        {
            foreach (var stmt in result.Statements)
            {
                Console.WriteLine($"-- [{stmt.Category}] {stmt.TargetObject}: {stmt.Description}");
                Console.WriteLine(stmt.Sql);
            }
        }

        foreach (var err in result.Errors)
        {
            Console.Error.WriteLine($"  - {err}");
        }
    }
}
