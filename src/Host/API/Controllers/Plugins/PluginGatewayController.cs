using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Plugins.Application.Commands.ForwardPluginGatewayRequest;

namespace API.Controllers.Plugins;

/// <summary>
/// Plugin Gateway API — forwards authenticated HTTP requests to Tier 2 (sandboxed) plugin servers.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/plugin-gateway")]
[Authorize]
[BelongsToModule("Plugins")]
[EnableRateLimiting("per-user")]
public class PluginGatewayController(ISender mediator) : ControllerBase
{
    /// <summary>
    /// Forwards an HTTP request to the Tier 2 plugin server identified by <paramref name="installationId"/>.
    /// Supports all HTTP methods (GET, POST, PUT, PATCH, DELETE) via catch-all route.
    /// </summary>
    [HttpGet("{installationId}/{**path}")]
    [HttpPost("{installationId}/{**path}")]
    [HttpPut("{installationId}/{**path}")]
    [HttpPatch("{installationId}/{**path}")]
    [HttpDelete("{installationId}/{**path}")]
    [CustomerAccountOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Forward(
        string installationId,
        string path,
        CancellationToken ct
    )
    {
        string? bodyJson = null;
        if (Request.ContentLength > 0 && Request.Body.CanRead)
        {
            using var reader = new StreamReader(Request.Body, leaveOpen: true);
            bodyJson = await reader.ReadToEndAsync(ct);
        }

        var forwardHeaders = new Dictionary<string, string>();
        foreach (var h in Request.Headers)
        {
            if (!IsHopByHopHeader(h.Key))
            {
                forwardHeaders[h.Key] = h.Value.ToString();
            }
        }

        var result = await mediator.Send(
            new ForwardPluginGatewayRequestCommand(
                installationId,
                path ?? string.Empty,
                Request.Method,
                bodyJson,
                forwardHeaders
            ),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        var outcome = result.Value;
        if (outcome.StatusCode != StatusCodes.Status200OK)
        {
            return StatusCode(
                outcome.StatusCode,
                new ErrorResponse(
                    outcome.StatusCode,
                    outcome.ErrorCode ?? "PluginError",
                    outcome.ErrorMessage ?? "Plugin error."
                )
            );
        }

        return Content(outcome.BodyJson ?? string.Empty, "application/json");
    }

    /// <summary>Returns true for hop-by-hop headers that must not be forwarded.</summary>
    private static bool IsHopByHopHeader(string headerName) =>
        headerName.Equals("Connection", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Keep-Alive", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Upgrade", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Host", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Cookie", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase)
        || headerName.Equals("X-CSRF-Token", StringComparison.OrdinalIgnoreCase);
}
