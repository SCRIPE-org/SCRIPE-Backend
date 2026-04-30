using Core.Application.Abstractions.Payment;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Core.Application.Authorization;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Admin endpoint for querying and managing payment gateway configuration.
/// Allows platform administrators to see which gateways are enabled,
/// and provides gateway status information for the admin UI.
/// </summary>
[ApiController]
[Route("api/v1/payment-gateways")]
[BelongsToModule("Entitlements")]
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

        var gateways = Enum.GetValues<PaymentGatewayType>()
            .Where(g => g != PaymentGatewayType.Manual) // Manual is internal-only
            .Select(g => new GatewayStatusDto
            {
                Gateway = g.ToString(),
                Enabled = enabled.Contains(g),
                IsDefault = g == defaultGateway,
                SupportsRecurring = g != PaymentGatewayType.Paymob,
                SupportsBillingPortal = g == PaymentGatewayType.Stripe,
                SupportedFeatures = GetFeaturesForGateway(g)
            })
            .ToList();

        return Ok(new
        {
            defaultGateway = defaultGateway.ToString(),
            gateways
        });
    }

    /// <summary>
    /// Check if a specific gateway is enabled and healthy.
    /// </summary>
    [HttpGet("{gateway}")]
    public IActionResult GetGatewayStatus(string gateway)
    {
        if (!Enum.TryParse<PaymentGatewayType>(gateway, true, out var gatewayType))
            return BadRequest(new { error = $"Unknown gateway: {gateway}" });

        var isEnabled = _resolver.IsEnabled(gatewayType);

        return Ok(new GatewayStatusDto
        {
            Gateway = gatewayType.ToString(),
            Enabled = isEnabled,
            IsDefault = gatewayType == _resolver.DefaultGatewayType,
            SupportsRecurring = gatewayType != PaymentGatewayType.Paymob,
            SupportsBillingPortal = gatewayType == PaymentGatewayType.Stripe,
            SupportedFeatures = GetFeaturesForGateway(gatewayType)
        });
    }

    private static string[] GetFeaturesForGateway(PaymentGatewayType gateway) => gateway switch
    {
        PaymentGatewayType.Stripe => [
            "checkout", "recurring", "billing_portal", "payment_links",
            "webhooks", "refunds", "3d_secure", "multi_currency"
        ],
        PaymentGatewayType.PayPal => [
            "checkout", "recurring", "webhooks", "refunds", "multi_currency"
        ],
        PaymentGatewayType.Paymob => [
            "checkout", "tokenized_recurring", "webhooks",
            "mena_currencies", "mobile_wallet"
        ],
        _ => []
    };
}

public class GatewayStatusDto
{
    public string Gateway { get; set; } = string.Empty;
    public bool Enabled { get; set; }
    public bool IsDefault { get; set; }
    public bool SupportsRecurring { get; set; }
    public bool SupportsBillingPortal { get; set; }
    public string[] SupportedFeatures { get; set; } = [];
}
