namespace API.Controllers;

/// <summary>
/// Response payload for the database target diagnostic endpoint.
/// </summary>
public sealed class DatabaseTargetDiagnosticResponse
{
    /// <summary>
    /// Gets or sets the active database name.
    /// </summary>
    public string Database { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the active database server host.
    /// </summary>
    public string Server { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the active database server port.
    /// </summary>
    public int Port { get; set; }

    /// <summary>
    /// Gets or sets the current host environment name.
    /// </summary>
    public string Environment { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the configured database provider identifier.
    /// </summary>
    public string Provider { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the configured database mode (single or multi-database).
    /// </summary>
    public string Mode { get; set; } = string.Empty;
}
