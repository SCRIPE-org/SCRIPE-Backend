using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions.Payment;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Admin endpoint for querying and managing payment gateway configuration.
/// Allows platform administrators to see which gateways are enabled,
/// toggle their enabled state, and verify live connectivity.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v1/payment-gateways")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("payment_gateways")]
[Authorize]
[AdminOnly]
[PermissionRequired("payment_gateways.manage")]
[EnableRateLimiting("per-user")]
public class PaymentGatewaySettingsController : ControllerBase
{
    private readonly IPaymentGatewayResolver _resolver;

    public PaymentGatewaySettingsController(IPaymentGatewayResolver resolver)
    {
        _resolver = resolver;
    }

    /// <summary>
    /// Returns the list of all gateways and their enabled/disabled status.
    /// </summary>
    [HttpGet]
    public IActionResult GetGateways()
    {
        var enabled = _resolver.GetEnabledGateways();
        var defaultGateway = _resolver.DefaultGatewayType;

        var gateways = new List<GatewayStatusDto>();
        foreach (var g in Enum.GetValues<PaymentGatewayType>())
        {
            if (g != PaymentGatewayType.Manual && g != PaymentGatewayType.StripeConnect) // Manual and StripeConnect are excluded from config settings
            {
                gateways.Add(
                    new GatewayStatusDto
                    {
                        Gateway = g.ToString(),
                        Enabled = enabled.Contains(g),
                        IsDefault = g == defaultGateway,
                        SupportsRecurring =
                            g is PaymentGatewayType.Stripe or PaymentGatewayType.Paymob,
                        SupportsBillingPortal = g == PaymentGatewayType.Stripe,
                        SupportedFeatures = GetFeaturesForGateway(g),
                        RequiresApiKeys = true,
                        RegionNote = GetRegionNote(g),
                    }
                );
            }
        }

        return Ok(new { defaultGateway = defaultGateway.ToString(), gateways });
    }

    /// <summary>
    /// Check if a specific gateway is enabled and healthy.
    /// </summary>
    [HttpGet("{gateway}")]
    public IActionResult GetGatewayStatus(string gateway)
    {
        if (!Enum.TryParse<PaymentGatewayType>(gateway, true, out var gatewayType))
            return this.BadRequestError($"Unknown gateway: {gateway}");

        var isEnabled = _resolver.IsEnabled(gatewayType);

        return Ok(
            new GatewayStatusDto
            {
                Gateway = gatewayType.ToString(),
                Enabled = isEnabled,
                IsDefault = gatewayType == _resolver.DefaultGatewayType,
                SupportsRecurring =
                    gatewayType is PaymentGatewayType.Stripe or PaymentGatewayType.Paymob,
                SupportsBillingPortal = gatewayType == PaymentGatewayType.Stripe,
                SupportedFeatures = GetFeaturesForGateway(gatewayType),
                RequiresApiKeys = true,
                RegionNote = GetRegionNote(gatewayType),
            }
        );
    }

    /// <summary>
    /// Test live connection to a specific payment gateway.
    /// Calls the actual gateway API using the configured credentials —
    /// returns a real success/failure based on credential validity.
    /// </summary>
    [HttpPost("{gateway}/test-connection"), EnableRateLimiting("export-heavy")]
    public async Task<IActionResult> TestConnection(string gateway, CancellationToken ct)
    {
        if (!Enum.TryParse<PaymentGatewayType>(gateway, true, out var gatewayType))
            return this.BadRequestError($"Unknown gateway: {gateway}");

        if (!_resolver.IsEnabled(gatewayType))
        {
            return this.BadRequestError(
                $"Gateway '{gateway}' is not enabled. Set '{gateway}:Enabled' to true in appsettings.json and configure API credentials.",
                "GATEWAY_NOT_ENABLED"
            );
        }

        try
        {
            // Resolve the gateway and call VerifyConnectionAsync — this makes a real API call.
            var gatewayImpl = _resolver.Resolve(gatewayType);
            var isConnected = await gatewayImpl.VerifyConnectionAsync(ct);

            if (isConnected)
                return Ok(
                    new
                    {
                        success = true,
                        gateway,
                        message = $"Successfully connected to {gateway} API. Credentials are valid.",
                    }
                );

            return StatusCode(
                StatusCodes.Status502BadGateway,
                new ErrorResponse(
                    StatusCodes.Status502BadGateway,
                    "GATEWAY_CREDENTIALS_INVALID",
                    $"Gateway '{gateway}' responded but credentials appear invalid. Check your ClientId/ClientSecret/ApiKey in appsettings.json."
                )
            );
        }
        catch (InvalidOperationException)
        {
            return this.BadRequestError(
                $"Gateway '{gateway}' is not configured or is missing required credentials.",
                "GATEWAY_NOT_CONFIGURED"
            );
        }
        catch (HttpRequestException)
        {
            return StatusCode(
                StatusCodes.Status502BadGateway,
                new ErrorResponse(
                    StatusCodes.Status502BadGateway,
                    "GATEWAY_NETWORK_ERROR",
                    $"Network error while contacting {gateway} API."
                )
            );
        }
        catch (Exception)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new ErrorResponse(
                    StatusCodes.Status500InternalServerError,
                    ErrorCodes.InternalError,
                    $"Unexpected error testing {gateway} connection."
                )
            );
        }
    }

    /// <summary>
    /// Toggle the enabled state of a specific payment gateway.
    ///
    /// NOTE: Gateway enabled/disabled state is controlled by appsettings.json
    /// (PaymentGateways:PayPalEnabled, PaymentGateways:PaymobEnabled).
    /// This endpoint returns the current state and instructions for changing it.
    /// A future enhancement can persist this in a DB table to avoid restarts.
    /// </summary>
    [HttpPost("{gateway}/toggle")]
    public IActionResult ToggleStatus(string gateway, [FromBody] ToggleGatewayRequest req)
    {
        if (!Enum.TryParse<PaymentGatewayType>(gateway, true, out var gatewayType))
            return this.BadRequestError($"Unknown gateway: {gateway}");

        var currentlyEnabled = _resolver.IsEnabled(gatewayType);

        if (currentlyEnabled == req.Enabled)
        {
            return Ok(
                new
                {
                    success = true,
                    gateway,
                    enabled = req.Enabled,
                    message = $"Gateway '{gateway}' is already {(req.Enabled ? "enabled" : "disabled")}.",
                }
            );
        }

        // The gateway state is config-driven.
        // We return the configuration key the operator must change.
        var configKey = gatewayType switch
        {
            PaymentGatewayType.PayPal => "PaymentGateways:PayPalEnabled + PayPal:Enabled",
            PaymentGatewayType.Paymob => "PaymentGateways:PaymobEnabled + Paymob:Enabled",
            PaymentGatewayType.Stripe => "Stripe:Enabled",
            _ => $"{gateway}:Enabled",
        };

        return Ok(
            new
            {
                success = true,
                gateway,
                requestedState = req.Enabled,
                currentState = currentlyEnabled,
                configKey,
                message = $"To {(req.Enabled ? "enable" : "disable")} '{gateway}', "
                    + $"set '{configKey}' in appsettings.json and restart the application. "
                    + "Hot-reload support is planned for a future release.",
                actionRequired = "config_change",
            }
        );
    }

    // â”€â”€ Private Helpers â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    private static string[] GetFeaturesForGateway(PaymentGatewayType gateway) =>
        gateway switch
        {
            PaymentGatewayType.Stripe =>
            [
                "checkout",
                "recurring",
                "billing_portal",
                "payment_links",
                "webhooks",
                "refunds",
                "3d_secure",
                "multi_currency",
                "connect",
            ],
            PaymentGatewayType.PayPal =>
            [
                "checkout",
                "recurring",
                "webhooks",
                "refunds",
                "multi_currency",
                "one_click_pay",
            ],
            PaymentGatewayType.Paymob =>
            [
                "checkout",
                "tokenized_recurring",
                "webhooks",
                "mena_currencies",
                "mobile_wallet",
                "installments",
            ],
            _ => [],
        };

    private static string GetRegionNote(PaymentGatewayType gateway) =>
        gateway switch
        {
            PaymentGatewayType.Stripe => "Global",
            PaymentGatewayType.PayPal => "Global",
            PaymentGatewayType.Paymob => "MENA (Egypt, Saudi Arabia, UAE, Pakistan)",
            _ => "Unknown",
        };
}

/// <summary>
/// Represents the ToggleGatewayRequest type.
/// </summary>
public class ToggleGatewayRequest
{
    public bool Enabled { get; set; }
}

/// <summary>
/// Represents the GatewayStatusDto type.
/// </summary>
public class GatewayStatusDto
{
    public string Gateway { get; set; } = string.Empty;
    public bool Enabled { get; set; }
    public bool IsDefault { get; set; }
    public bool SupportsRecurring { get; set; }
    public bool SupportsBillingPortal { get; set; }
    public bool RequiresApiKeys { get; set; }
    public string RegionNote { get; set; } = string.Empty;
    public string[] SupportedFeatures { get; set; } = [];
}
