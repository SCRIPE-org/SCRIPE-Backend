using Asp.Versioning;
using Core.Application.Abstractions.Integrations;
using Core.Application.Authorization;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Integrations controller — manages external system connections,
/// connector discovery, and integration testing.
///
/// Permissions:
/// - integrations.view — list integrations and connectors
/// - integrations.create — create new integration connections
/// - integrations.update — update integration configuration
/// - integrations.delete — remove integrations
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[AdminOnly]
[BelongsToModule("Identity")]
public class IntegrationsController : ControllerBase
{
    private readonly IIntegrationRegistry _registry;

    public IntegrationsController(IIntegrationRegistry registry)
    {
        _registry = registry;
    }

    /// <summary>
    /// List all available connector types with their capabilities.
    /// </summary>
    [HttpGet("connectors")]
    [PermissionRequired("integrations.view")]
    public IActionResult GetConnectorTypes()
    {
        var connectors = _registry.GetConnectorInfos();
        return Ok(connectors);
    }

    /// <summary>
    /// Test an integration connection with the provided configuration.
    /// </summary>
    [HttpPost("connectors/{type}/test")]
    [PermissionRequired("integrations.create")]
    public async Task<IActionResult> TestConnection(ConnectorType type, [FromBody] TestConnectionRequest request, CancellationToken ct)
    {
        var connector = _registry.GetByType(type);
        if (connector == null) return NotFound($"Connector type '{type}' is not supported.");

        var result = await connector.TestConnectionAsync(request.ConfigJson, ct);
        return Ok(result);
    }

    /// <summary>
    /// Validate connector configuration without testing the connection.
    /// </summary>
    [HttpPost("connectors/{type}/validate")]
    [PermissionRequired("integrations.create")]
    public async Task<IActionResult> ValidateConfig(ConnectorType type, [FromBody] ValidateConfigRequest request, CancellationToken ct)
    {
        var connector = _registry.GetByType(type);
        if (connector == null) return NotFound($"Connector type '{type}' is not supported.");

        var result = await connector.ValidateConfigAsync(request.ConfigJson, ct);
        return Ok(result);
    }

    /// <summary>
    /// Send a test payload through a connector.
    /// </summary>
    [HttpPost("connectors/{type}/send")]
    [PermissionRequired("integrations.update")]
    public async Task<IActionResult> Send(ConnectorType type, [FromBody] SendPayloadRequest request, CancellationToken ct)
    {
        var connector = _registry.GetByType(type);
        if (connector == null) return NotFound($"Connector type '{type}' is not supported.");

        var payload = new IntegrationPayload
        {
            EventType = request.EventType,
            EntityType = request.EntityType,
            EntityId = request.EntityId,
            DataJson = request.DataJson ?? "{}",
            Timestamp = DateTime.UtcNow,
            TenantId = request.TenantId,
        };

        var result = await connector.SendAsync(request.ConfigJson, payload, ct);
        return Ok(result);
    }
}

public record TestConnectionRequest(string ConfigJson);
public record ValidateConfigRequest(string ConfigJson);
public record SendPayloadRequest(
    string ConfigJson,
    string EventType,
    string EntityType,
    Guid? EntityId,
    string? DataJson,
    Guid? TenantId);
