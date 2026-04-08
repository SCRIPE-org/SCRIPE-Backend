using Asp.Versioning;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Services;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Developer portal controller — provides API exploration, webhook testing,
/// SDK examples, and platform health information for API integrators.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/developer")]
[AdminOnly]
[BelongsToModule("Identity")]
public class DeveloperPortalController : ControllerBase
{
    private readonly IMediator _mediator;

    public DeveloperPortalController(IMediator mediator)
    {
        _mediator = mediator;
    }

    // ════════════════════════════════════════════
    //  API OVERVIEW
    // ════════════════════════════════════════════

    /// <summary>
    /// Get platform API overview: version, modules, endpoints count, auth methods.
    /// </summary>
    [HttpGet("overview")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetApiOverview()
    {
        return Ok(new
        {
            platform = "NEXORA",
            apiVersion = "1.0",
            authMethods = new[] { "JWT Bearer", "API Key" },
            modules = new[]
            {
                new { name = "Identity", version = "1.0", status = "Stable" },
                new { name = "Entitlements", version = "1.0", status = "Stable" },
            },
            documentation = "/swagger",
            healthEndpoints = new
            {
                liveness = "/health",
                readiness = "/health/ready",
            },
        });
    }

    // ════════════════════════════════════════════
    //  WEBHOOK TESTING
    // ════════════════════════════════════════════

    /// <summary>
    /// Send a test webhook payload to a specified URL.
    /// </summary>
    [HttpPost("webhooks/test")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> TestWebhook(
        [FromBody] WebhookTestRequest request,
        [FromServices] WebhookTestService webhookTestService,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Url))
            return BadRequest(new { error = "Webhook URL is required." });

        var result = await webhookTestService.SendTestAsync(
            request.Url,
            request.EventType ?? "test.ping",
            ct
        );

        return Ok(result);
    }

    /// <summary>
    /// Get available webhook event types with descriptions.
    /// </summary>
    [HttpGet("webhooks/events")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetWebhookEventTypes()
    {
        return Ok(new[]
        {
            new { type = "admin.created", description = "Fired when a new admin is created." },
            new { type = "admin.updated", description = "Fired when an admin profile is updated." },
            new { type = "admin.deleted", description = "Fired when an admin is soft-deleted." },
            new { type = "tenant.created", description = "Fired when a new tenant is provisioned." },
            new { type = "tenant.updated", description = "Fired when tenant settings change." },
            new { type = "user.registered", description = "Fired when a user registers." },
            new { type = "user.login", description = "Fired on successful user login." },
            new { type = "role.changed", description = "Fired when a role's permissions change." },
            new { type = "dsr.submitted", description = "Fired when a data subject request is submitted." },
            new { type = "dsr.completed", description = "Fired when a DSR is fully processed." },
            new { type = "security.alert", description = "Fired when an anomaly is detected." },
            new { type = "test.ping", description = "Test event for webhook validation." },
        });
    }

    // ════════════════════════════════════════════
    //  SDK EXAMPLES
    // ════════════════════════════════════════════

    /// <summary>
    /// Get code examples for common API integrations.
    /// </summary>
    [HttpGet("sdk/examples")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetSdkExamples([FromQuery] string? language = null)
    {
        var examples = new
        {
            javascript = new
            {
                auth = "const response = await fetch('/api/v1/auth/login', { method: 'POST', body: JSON.stringify({ email, password }) });",
                listAdmins = "const admins = await fetch('/api/v1/admins?page=1&pageSize=20', { headers: { 'Authorization': `Bearer ${token}` } });",
            },
            csharp = new
            {
                auth = "var result = await httpClient.PostAsJsonAsync(\"/api/v1/auth/login\", new { email, password });",
                listAdmins = "httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(\"Bearer\", token);",
            },
            curl = new
            {
                auth = "curl -X POST /api/v1/auth/login -H 'Content-Type: application/json' -d '{\"email\":\"...\",\"password\":\"...\"}'",
                listAdmins = "curl /api/v1/admins?page=1 -H 'Authorization: Bearer <token>'",
            },
        };

        return Ok(examples);
    }

    // ════════════════════════════════════════════
    //  PLATFORM HEALTH (DEVELOPER VIEW)
    // ════════════════════════════════════════════

    /// <summary>
    /// Get detailed platform health for developers (more info than standard /health).
    /// </summary>
    [HttpGet("health")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetDeveloperHealth()
    {
        return Ok(new
        {
            status = "healthy",
            timestamp = DateTime.UtcNow,
            uptime = Environment.TickCount64 / 1000,
            runtime = new
            {
                framework = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
                os = System.Runtime.InteropServices.RuntimeInformation.OSDescription,
            },
        });
    }
}

/// <summary>
/// Request body for webhook test endpoint.
/// </summary>
public sealed record WebhookTestRequest(
    string? Url,
    string? EventType
);
