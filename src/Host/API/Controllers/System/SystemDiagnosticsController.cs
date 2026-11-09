using API.Extensions;
using Asp.Versioning;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace API.Controllers;

/// <summary>
/// Lightweight diagnostic endpoint for environment verification and database targeting verification.
/// Used by automated acceptance test runners (e.g. Playwright) to guarantee the backend API is
/// actively connected to an isolated test database (e.g. SCRIPE_UAT) before executing mutating tests.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/system/diagnostics")]
[BelongsToModule("System")]
[AllowAnonymous]
[EnableRateLimiting("per-user")]
public class SystemDiagnosticsController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;

    public SystemDiagnosticsController(IConfiguration configuration, IHostEnvironment environment)
    {
        _configuration = configuration;
        _environment = environment;
    }

    /// <summary>
    /// Returns the active database targeting parameters (database name, server host, and port).
    /// </summary>
    [HttpGet("database-target")]
    [ProducesResponseType(typeof(DatabaseTargetDiagnosticResponse), StatusCodes.Status200OK)]
    public IActionResult GetDatabaseTarget()
    {
        // Infrastructure disclosure: only available in Development/Testing, or when explicitly enabled
        // via Diagnostics:EnableDatabaseTarget (default false). Hidden (404) otherwise.
        if (
            !_environment.IsDevelopment()
            && !_environment.IsEnvironment("Testing")
            && !_configuration.GetValue<bool>("Diagnostics:EnableDatabaseTarget")
        )
            return NotFound();

        var (database, server, port, provider, mode) = HostConfiguration.GetActiveDatabaseTarget(
            _configuration
        );

        var response = new DatabaseTargetDiagnosticResponse
        {
            Database = database,
            Server = server,
            Port = port,
            Environment = _environment.EnvironmentName,
            Provider = provider,
            Mode = mode,
        };

        return Ok(response);
    }
}

/// <summary>
/// Response payload for database target diagnostic endpoint.
/// </summary>
public class DatabaseTargetDiagnosticResponse
{
    public string Database { get; set; } = string.Empty;
    public string Server { get; set; } = string.Empty;
    public int Port { get; set; }
    public string Environment { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Mode { get; set; } = string.Empty;
}
