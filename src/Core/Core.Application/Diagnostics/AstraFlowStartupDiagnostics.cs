using AstraFlow.Diagnostics;
using AstraFlow.Mapper;
using AstraFlow.Mapper.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Application.Diagnostics;

/// <summary>
/// Runs AstraFlow startup diagnostics immediately after <c>WebApplication.Build()</c> and writes
/// structured findings to the application logger.
///
/// <para>
/// Behavior is driven entirely by <see cref="ScripeAstraFlowDiagnosticsOptions"/> bound from
/// the <c>AstraFlow:Diagnostics</c> section in <c>appsettings.json</c>.
/// </para>
///
/// <para>
/// Finding severity map → log level:
/// <list type="bullet">
///   <item><description>Info    → Debug</description></item>
///   <item><description>Warning → Warning</description></item>
///   <item><description>Error   → Error</description></item>
///   <item><description>Fatal   → Critical</description></item>
/// </list>
/// </para>
/// </summary>
public static class AstraFlowStartupDiagnostics
{
    /// <summary>
    /// Resolves <see cref="IAstraFlowDiagnosticsReporter"/> from the final DI container,
    /// runs the report, logs all qualifying findings, and optionally throws on errors.
    /// </summary>
    /// <param name="services">The built application's <see cref="IServiceProvider"/>.</param>
    /// <param name="options">Diagnostics options loaded from configuration.</param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when <paramref name="options"/>.<see cref="ScripeAstraFlowDiagnosticsOptions.ThrowOnErrors"/> is <c>true</c>
    /// and the report contains one or more Error or Fatal findings.
    /// </exception>
    public static void RunAndLog(
        IServiceProvider services,
        ScripeAstraFlowDiagnosticsOptions options
    )
    {
        var loggerFactory = services.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("AstraFlow.Diagnostics");

        var reporter = services.GetRequiredService<IAstraFlowDiagnosticsReporter>();
        var report = reporter.CreateReport();
        var summary = report.Summary;

        // ── Summary banner ────────────────────────────────────────────────
        logger.LogInformation(
            "AstraFlow Diagnostics (v1.6.0) — "
                + "Handlers: {Handlers} | NotificationHandlers: {NotificationHandlers} | "
                + "Behaviors: {Behaviors} | MappingRules: {MappingRules} | "
                + "MappingPlans: {MappingPlans} | Projections: {Projections} | "
                + "Findings: {Total} (Warn: {Warnings}, Error: {Errors})",
            summary.RequestHandlerCount,
            summary.NotificationHandlerCount,
            summary.PipelineBehaviorCount,
            summary.MappingRuleCount,
            summary.MappingPlanCount,
            summary.ProjectionCount,
            summary.InfoCount + summary.WarningCount + summary.ErrorCount + summary.FatalCount,
            summary.WarningCount,
            summary.ErrorCount
        );

        // ── Full Markdown report (optional, development-grade verbosity) ──
        if (options.LogFullMarkdownReport)
        {
            logger.LogDebug(
                "AstraFlow Diagnostics Full Report:\n{MarkdownReport}",
                reporter.CreateMarkdownReport()
            );
        }

        // ── Per-finding structured logging ────────────────────────────────
        var minimumSeverity = ParseSeverity(options.MinimumLogSeverity);

        foreach (var finding in report.Findings)
        {
            if (finding.Severity < minimumSeverity)
                continue;

            switch (finding.Severity)
            {
                case DiagnosticSeverity.Info:
                    logger.LogDebug("[{Code}] {Message}", finding.Code, finding.Message);
                    break;

                case DiagnosticSeverity.Warning:
                    logger.LogWarning("[{Code}] {Message}", finding.Code, finding.Message);
                    break;

                case DiagnosticSeverity.Error:
                    logger.LogError("[{Code}] {Message}", finding.Code, finding.Message);
                    break;

                case DiagnosticSeverity.Fatal:
                    logger.LogCritical("[{Code}] {Message}", finding.Code, finding.Message);
                    break;
            }
        }

        // ── Throw-on-errors guard ─────────────────────────────────────────
        if (options.ThrowOnErrors && summary.HasErrors)
        {
            var errorCodes = string.Join(
                ", ",
                report
                    .Findings.Where(f => f.Severity >= DiagnosticSeverity.Error)
                    .Select(f => f.Code)
            );

            throw new InvalidOperationException(
                $"AstraFlow startup diagnostics detected {summary.ErrorCount} error(s) "
                    + $"[{errorCodes}]. Fix these before the application can start. "
                    + $"To skip this check, set 'AstraFlow:Diagnostics:ThrowOnErrors' to false in appsettings.json."
            );
        }
    }

    /// <summary>
    /// Validates registered AstraFlow projections against an EF Core <see cref="DbContext"/>
    /// using <c>AstraFlow.Mapper.EntityFrameworkCore</c> SQL translation checks without executing queries.
    /// </summary>
    public static EfCoreProjectionValidationReport ValidateDatabaseProjections(
        DbContext dbContext,
        IProjectionRegistry projectionRegistry,
        IReadOnlyDictionary<Type, object>? parameterSamples = null
    )
    {
        return parameterSamples is null
            ? dbContext.ValidateProjectionTranslations(projectionRegistry)
            : dbContext.ValidateProjectionTranslations(projectionRegistry, parameterSamples);
    }

    // ─────────────────────────────────────────────────────────────────────
    private static DiagnosticSeverity ParseSeverity(string value) =>
        value.ToUpperInvariant() switch
        {
            "INFO" or "INFORMATION" => DiagnosticSeverity.Info,
            "WARNING" or "WARN" => DiagnosticSeverity.Warning,
            "ERROR" => DiagnosticSeverity.Error,
            "FATAL" or "CRITICAL" => DiagnosticSeverity.Fatal,
            _ => DiagnosticSeverity.Warning,
        };
}
