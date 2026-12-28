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
            "AstraFlow Diagnostics ({Version}) — "
                + "Handlers: {Handlers} | NotificationHandlers: {NotificationHandlers} | "
                + "Behaviors: {Behaviors} | MappingRules: {MappingRules} | "
                + "MappingPlans: {MappingPlans} | Projections: {Projections} | "
                + "Findings: {Total} (Warn: {Warnings}, Error: {Errors})",
            typeof(IAstraFlowDiagnosticsReporter).Assembly.GetName().Version?.ToString(3),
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

        if (options.ValidateProjectionCatalog)
        {
            ValidateActiveDatabaseProjections(services, logger, options.ThrowOnErrors);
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
        if (!dbContext.Database.IsRelational())
        {
            throw new InvalidOperationException(
                $"AstraFlow EF projection validation requires a configured relational provider for '{dbContext.GetType().FullName}'. "
                    + $"Current provider: '{dbContext.Database.ProviderName ?? "<unconfigured>"}'."
            );
        }

        var entityTypes = dbContext
            .Model.GetEntityTypes()
            .Select(entityType => entityType.ClrType)
            .ToHashSet();
        var contextRegistrations = projectionRegistry
            .Registrations.Where(registration => entityTypes.Contains(registration.SourceType))
            .ToArray();
        var contextRegistry = new DbContextProjectionRegistry(
            projectionRegistry,
            contextRegistrations,
            entityTypes
        );

        if (contextRegistrations.Length == 0)
        {
            return new EfCoreProjectionValidationReport(
                Array.Empty<EfCoreProjectionValidationFinding>(),
                dbContext.Database.ProviderName ?? "Unknown relational provider",
                0
            );
        }

        return parameterSamples is null
            ? dbContext.ValidateProjectionTranslations(contextRegistry)
            : dbContext.ValidateProjectionTranslations(contextRegistry, parameterSamples);
    }

    private static void ValidateActiveDatabaseProjections(
        IServiceProvider services,
        ILogger logger,
        bool throwOnErrors
    )
    {
        using var scope = services.CreateScope();
        var scopedServices = scope.ServiceProvider;
        var projectionRegistry = scopedServices.GetRequiredService<IProjectionRegistry>();
        var dbContexts = scopedServices
            .GetServices<DbContext>()
            .Distinct<DbContext>(ReferenceEqualityComparer.Instance)
            .ToArray();

        if (dbContexts.Length == 0)
        {
            logger.LogWarning(
                "AstraFlow EF projection validation was enabled, but no active DbContext registrations were available."
            );
            return;
        }

        var findings = new List<EfCoreProjectionValidationFinding>();
        var validatedContextCount = 0;
        var skippedContextCount = 0;

        foreach (var dbContext in dbContexts)
        {
            var hasApplicableProjections = projectionRegistry.Registrations.Any(registration =>
                dbContext.Model.FindEntityType(registration.SourceType) is not null
            );
            if (!hasApplicableProjections)
                continue;

            // Translation checks use the provider configured for this module context.
            // IsRelational and ToQueryString build provider SQL only; they do not open a
            // connection or execute a database query.
            if (!dbContext.Database.IsRelational())
            {
                skippedContextCount++;
                logger.LogWarning(
                    "Skipping AstraFlow EF projection validation for {DbContextType}: no configured relational provider is available.",
                    dbContext.GetType().FullName
                );
                continue;
            }

            var contextReport = ValidateDatabaseProjections(dbContext, projectionRegistry);
            validatedContextCount++;
            findings.AddRange(contextReport.Findings);

            logger.LogInformation(
                "AstraFlow EF projection validation checked {ProjectionCount} projection(s) for {DbContextType} with provider {ProviderName}.",
                contextReport.ValidatedProjectionCount,
                dbContext.GetType().FullName,
                contextReport.ProviderName
            );

            foreach (var finding in contextReport.Findings)
            {
                logger.LogError(
                    "[{Code}] AstraFlow projection validation failed for {DbContextType} using {ProviderName}: {Message}",
                    finding.Code,
                    dbContext.GetType().FullName,
                    contextReport.ProviderName,
                    finding.Message
                );
            }
        }

        if (validatedContextCount == 0)
        {
            logger.LogWarning(
                "AstraFlow EF projection validation found no applicable projections on configured relational DbContexts. Skipped contexts: {SkippedContextCount}.",
                skippedContextCount
            );
        }

        if (throwOnErrors && findings.Count > 0)
        {
            var codes = string.Join(", ", findings.Select(finding => finding.Code).Distinct());
            throw new InvalidOperationException(
                $"AstraFlow EF projection validation detected {findings.Count} finding(s) [{codes}]. "
                    + "Fix provider translation issues before application startup."
            );
        }
    }

    private sealed class DbContextProjectionRegistry(
        IProjectionRegistry inner,
        IReadOnlyList<ProjectionRegistration> registrations,
        IReadOnlySet<Type> entityTypes
    ) : IProjectionRegistry, IParameterizedProjectionRegistry
    {
        public IReadOnlyList<ProjectionRegistration> Registrations { get; } = registrations;

        IReadOnlyList<ProjectionRegistration> IParameterizedProjectionRegistry.Registrations =>
            Registrations;

        public IProjection<TSource, TDestination> Get<TSource, TDestination>()
        {
            EnsureSourceIsMapped(typeof(TSource));
            return inner.Get<TSource, TDestination>();
        }

        public IProjection<TSource, TDestination> Get<TSource, TDestination>(string name)
        {
            EnsureSourceIsMapped(typeof(TSource));
            return inner.Get<TSource, TDestination>(name);
        }

        public bool TryGet<TSource, TDestination>(out IProjection<TSource, TDestination> projection)
        {
            if (!entityTypes.Contains(typeof(TSource)))
            {
                projection = default!;
                return false;
            }

            return inner.TryGet(out projection);
        }

        public bool TryGet<TSource, TDestination>(
            string name,
            out IProjection<TSource, TDestination> projection
        )
        {
            if (!entityTypes.Contains(typeof(TSource)))
            {
                projection = default!;
                return false;
            }

            return inner.TryGet(name, out projection);
        }

        public IParameterizedProjection<TSource, TDestination, TParameters> GetParameterized<
            TSource,
            TDestination,
            TParameters
        >()
        {
            EnsureSourceIsMapped(typeof(TSource));
            return ParameterizedRegistry.GetParameterized<TSource, TDestination, TParameters>();
        }

        public IParameterizedProjection<TSource, TDestination, TParameters> GetParameterized<
            TSource,
            TDestination,
            TParameters
        >(string name)
        {
            EnsureSourceIsMapped(typeof(TSource));
            return ParameterizedRegistry.GetParameterized<TSource, TDestination, TParameters>(name);
        }

        public bool TryGetParameterized<TSource, TDestination, TParameters>(
            out IParameterizedProjection<TSource, TDestination, TParameters> projection
        )
        {
            if (!entityTypes.Contains(typeof(TSource)))
            {
                projection = default!;
                return false;
            }

            return ParameterizedRegistry.TryGetParameterized(out projection);
        }

        public bool TryGetParameterized<TSource, TDestination, TParameters>(
            string name,
            out IParameterizedProjection<TSource, TDestination, TParameters> projection
        )
        {
            if (!entityTypes.Contains(typeof(TSource)))
            {
                projection = default!;
                return false;
            }

            return ParameterizedRegistry.TryGetParameterized(name, out projection);
        }

        private IParameterizedProjectionRegistry ParameterizedRegistry =>
            inner as IParameterizedProjectionRegistry
            ?? throw new InvalidOperationException(
                "AstraFlow parameterized projections require IParameterizedProjectionRegistry."
            );

        private void EnsureSourceIsMapped(Type sourceType)
        {
            if (!entityTypes.Contains(sourceType))
            {
                throw new InvalidOperationException(
                    $"Projection source '{sourceType.FullName}' is not mapped by this DbContext."
                );
            }
        }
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
