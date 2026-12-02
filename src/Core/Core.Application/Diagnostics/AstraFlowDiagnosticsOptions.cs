namespace Core.Application.Diagnostics;

/// <summary>
/// Configuration options for AstraFlow startup diagnostics.
/// Loaded from the <c>AstraFlow:Diagnostics</c> section in appsettings.json.
/// Controls AstraFlow registration, mapping, projection, and endpoint diagnostics.
/// </summary>
public sealed class ScripeAstraFlowDiagnosticsOptions
{
    /// <summary>Configuration section path.</summary>
    public const string SectionName = "AstraFlow:Diagnostics";

    /// <summary>
    /// When true, diagnostics will scan for registered request contracts that have no handler (AFD103).
    /// Mirrors <c>Mediator.ValidateRequestHandlerCoverage</c> but exposed independently for fine-grained control.
    /// Default: <c>true</c>.
    /// </summary>
    public bool ValidateRequestCoverage { get; set; } = true;

    /// <summary>
    /// When true, diagnostics will invoke the mapper catalog validator and surface any mapping conflicts (AFD301).
    /// Default: <c>true</c>.
    /// </summary>
    public bool ValidateMappingCatalog { get; set; } = true;

    /// <summary>
    /// When true, startup validates registered projections against each active relational
    /// DbContext whose EF model contains the projection source type. Validation uses the
    /// configured provider to generate SQL and never opens a connection or executes a query.
    ///
    /// This provider-translation pass is opt-in because its startup work grows with the
    /// active projection and provider count. The mapper's own projection catalog validation
    /// remains independent and continues to run according to <see cref="AstraFlow.Mapper.MappingOptions"/>.
    /// Default: <c>false</c>.
    /// </summary>
    public bool ValidateProjectionCatalog { get; set; }

    /// <summary>
    /// When true, successful registration counts are emitted as informational findings (AFD000).
    /// Default: <c>true</c>.
    /// </summary>
    public bool IncludeInfoFindings { get; set; } = true;

    /// <summary>
    /// When true, any Error or Fatal findings detected at startup will cause the application to throw
    /// an <see cref="InvalidOperationException"/> and abort startup. Strongly recommended for production.
    /// Default: <c>true</c>.
    /// </summary>
    public bool ThrowOnErrors { get; set; } = true;

    /// <summary>
    /// When true, the full Markdown diagnostic report is written to the logger at startup.
    /// Useful in development. When false only findings above <see cref="MinimumLogSeverity"/> are logged.
    /// Default: <c>false</c>.
    /// </summary>
    public bool LogFullMarkdownReport { get; set; }

    /// <summary>
    /// Minimum finding severity to write to the logger.
    /// Accepted values (case-insensitive): <c>Info</c>, <c>Warning</c>, <c>Error</c>, <c>Fatal</c>.
    /// Default: <c>Warning</c>.
    /// </summary>
    public string MinimumLogSeverity { get; set; } = "Warning";

    /// <summary>
    /// When true, a development-only endpoint (<c>GET /diagnostics/astraflow</c>) is registered
    /// to expose the JSON and Markdown reports. Ignored (never registered) outside Development.
    /// Default: <c>true</c>.
    /// </summary>
    public bool EnableDiagnosticsEndpoint { get; set; } = true;
}
