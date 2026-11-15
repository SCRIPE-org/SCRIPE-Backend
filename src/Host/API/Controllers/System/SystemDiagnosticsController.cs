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
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/system/diagnostics")]
[BelongsToModule("System")]
[AllowAnonymous]
[EnableRateLimiting("per-user")]
public sealed class SystemDiagnosticsController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;

    /// <summary>
    /// Initializes a new instance of the <see cref="SystemDiagnosticsController"/> class.
    /// </summary>
    /// <param name="configuration">The application configuration provider.</param>
    /// <param name="environment">The hosting environment descriptor.</param>
    public SystemDiagnosticsController(
        IConfiguration configuration,
        IHostEnvironment environment
    )
    {
        _configuration = configuration;
        _environment = environment;
    }

    /// <summary>
    /// Returns the active database targeting parameters including database name, server host, and port.
    /// </summary>
    /// <returns>The active database target diagnostic payload, or 404 when disabled.</returns>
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
