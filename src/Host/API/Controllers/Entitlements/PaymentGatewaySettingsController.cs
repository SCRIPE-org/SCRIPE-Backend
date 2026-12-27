using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Billing.TestPaymentGatewayConnection;
using Entitlements.Application.Queries.Billing.PaymentGatewaySettings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// User endpoint for querying and managing payment gateway configuration.
/// Allows platform operators to see which gateways are enabled,
/// inspect toggle instructions, and verify live connectivity.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v1/payment-gateways")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("payment_gateways")]
[Authorize]
[OperationalUserOnly]
[PermissionRequired("payment_gateways.manage")]
[EnableRateLimiting("per-user")]
public class PaymentGatewaySettingsController(ISender mediator) : ControllerBase
{
    /// <summary>
    /// Returns the list of all gateways and their enabled/disabled status.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetGateways(CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetPaymentGatewaysQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Check if a specific gateway is enabled and healthy.
    /// </summary>
    [HttpGet("{gateway}")]
    public async Task<IActionResult> GetGatewayStatus(
        string gateway,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetPaymentGatewayStatusQuery(gateway), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Test live connection to a specific payment gateway.
    /// </summary>
    [HttpPost("{gateway}/test-connection"), EnableRateLimiting("export-heavy")]
    public async Task<IActionResult> TestConnection(string gateway, CancellationToken ct = default)
    {
        var result = await mediator.Send(new TestPaymentGatewayConnectionCommand(gateway), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        var outcome = result.Value;
        if (outcome.Success)
        {
            return Ok(
                new
                {
                    success = true,
                    gateway = outcome.Gateway,
                    message = outcome.Message,
                }
            );
        }

        return outcome.StatusCode == StatusCodes.Status400BadRequest
            ? this.BadRequestError(outcome.Message, outcome.ErrorCode ?? ErrorCodes.InvalidFormat)
            : StatusCode(
                outcome.StatusCode,
                new ErrorResponse(
                    outcome.StatusCode,
                    outcome.ErrorCode ?? ErrorCodes.InternalError,
                    outcome.Message
                )
            );
    }

    /// <summary>
    /// Toggle the enabled state of a specific payment gateway.
    /// </summary>
    [HttpPost("{gateway}/toggle")]
    public async Task<IActionResult> ToggleStatus(
        string gateway,
        [FromBody] ToggleGatewayRequest req,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetPaymentGatewayToggleInfoQuery(gateway, req.Enabled),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

/// <summary>Request payload for gateway toggle instructions.</summary>
public class ToggleGatewayRequest
{
    public bool Enabled { get; set; }
}
