using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;

namespace Entitlements.Application.Queries.Billing.PaymentGatewaySettings;

/// <summary>Describes a configured payment gateway and its capabilities.</summary>
public sealed class GatewayStatusDto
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

/// <summary>Summary of all configured payment gateways.</summary>
public sealed record PaymentGatewaysOverviewResponse(
    string DefaultGateway,
    IReadOnlyList<GatewayStatusDto> Gateways
);

/// <summary>Instruction payload when toggling a config-driven payment gateway.</summary>
public sealed record PaymentGatewayToggleResponse(
    bool Success,
    string Gateway,
    bool? Enabled,
    bool? RequestedState,
    bool? CurrentState,
    string? ConfigKey,
    string Message,
    string? ActionRequired
);

/// <summary>Lists all payment gateways and their enabled status.</summary>
public sealed record GetPaymentGatewaysQuery() : IQuery<Result<PaymentGatewaysOverviewResponse>>;

/// <summary>Gets configuration status for a specific payment gateway.</summary>
public sealed record GetPaymentGatewayStatusQuery(string Gateway)
    : IQuery<Result<GatewayStatusDto>>;

/// <summary>Computes configuration instructions for toggling a payment gateway.</summary>
public sealed record GetPaymentGatewayToggleInfoQuery(string Gateway, bool Enabled)
    : IQuery<Result<PaymentGatewayToggleResponse>>;

internal static class PaymentGatewayCatalogMetadata
{
    public static GatewayStatusDto BuildStatus(
        PaymentGatewayType gatewayType,
        bool isEnabled,
        PaymentGatewayType defaultGateway
    ) =>
        new()
        {
            Gateway = gatewayType.ToString(),
            Enabled = isEnabled,
            IsDefault = gatewayType == defaultGateway,
            SupportsRecurring =
                gatewayType is PaymentGatewayType.Stripe or PaymentGatewayType.Paymob,
            SupportsBillingPortal = gatewayType == PaymentGatewayType.Stripe,
            SupportedFeatures = GetFeatures(gatewayType),
            RequiresApiKeys = true,
            RegionNote = GetRegionNote(gatewayType),
        };

    private static string[] GetFeatures(PaymentGatewayType gateway) =>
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

/// <summary>Handles <see cref="GetPaymentGatewaysQuery"/>.</summary>
public sealed class GetPaymentGatewaysQueryHandler(IPaymentGatewayResolver resolver)
    : IRequestHandler<GetPaymentGatewaysQuery, Result<PaymentGatewaysOverviewResponse>>
{
    /// <inheritdoc />
    public Task<Result<PaymentGatewaysOverviewResponse>> Handle(
        GetPaymentGatewaysQuery request,
        CancellationToken ct
    )
    {
        var enabled = resolver.GetEnabledGateways();
        var defaultGateway = resolver.DefaultGatewayType;

        var gateways = Enum.GetValues<PaymentGatewayType>()
            .Where(g => g != PaymentGatewayType.Manual && g != PaymentGatewayType.StripeConnect)
            .Select(g =>
                PaymentGatewayCatalogMetadata.BuildStatus(g, enabled.Contains(g), defaultGateway)
            )
            .ToList();

        return Task.FromResult(
            Result.Success(new PaymentGatewaysOverviewResponse(defaultGateway.ToString(), gateways))
        );
    }
}

/// <summary>Handles <see cref="GetPaymentGatewayStatusQuery"/>.</summary>
public sealed class GetPaymentGatewayStatusQueryHandler(IPaymentGatewayResolver resolver)
    : IRequestHandler<GetPaymentGatewayStatusQuery, Result<GatewayStatusDto>>
{
    /// <inheritdoc />
    public Task<Result<GatewayStatusDto>> Handle(
        GetPaymentGatewayStatusQuery request,
        CancellationToken ct
    )
    {
        if (!Enum.TryParse<PaymentGatewayType>(request.Gateway, true, out var gatewayType))
        {
            return Task.FromResult(
                Result.Failure<GatewayStatusDto>(
                    Error.Validation(
                        ErrorCodes.InvalidFormat,
                        $"Unknown gateway: {request.Gateway}"
                    )
                )
            );
        }

        return Task.FromResult(
            Result.Success(
                PaymentGatewayCatalogMetadata.BuildStatus(
                    gatewayType,
                    resolver.IsEnabled(gatewayType),
                    resolver.DefaultGatewayType
                )
            )
        );
    }
}

/// <summary>Handles <see cref="GetPaymentGatewayToggleInfoQuery"/>.</summary>
public sealed class GetPaymentGatewayToggleInfoQueryHandler(IPaymentGatewayResolver resolver)
    : IRequestHandler<GetPaymentGatewayToggleInfoQuery, Result<PaymentGatewayToggleResponse>>
{
    /// <inheritdoc />
    public Task<Result<PaymentGatewayToggleResponse>> Handle(
        GetPaymentGatewayToggleInfoQuery request,
        CancellationToken ct
    )
    {
        if (!Enum.TryParse<PaymentGatewayType>(request.Gateway, true, out var gatewayType))
        {
            return Task.FromResult(
                Result.Failure<PaymentGatewayToggleResponse>(
                    Error.Validation(
                        ErrorCodes.InvalidFormat,
                        $"Unknown gateway: {request.Gateway}"
                    )
                )
            );
        }

        var currentlyEnabled = resolver.IsEnabled(gatewayType);
        if (currentlyEnabled == request.Enabled)
        {
            return Task.FromResult(
                Result.Success(
                    new PaymentGatewayToggleResponse(
                        true,
                        request.Gateway,
                        request.Enabled,
                        null,
                        null,
                        null,
                        $"Gateway '{request.Gateway}' is already {(request.Enabled ? "enabled" : "disabled")}.",
                        null
                    )
                )
            );
        }

        var configKey = gatewayType switch
        {
            PaymentGatewayType.PayPal => "PaymentGateways:PayPalEnabled + PayPal:Enabled",
            PaymentGatewayType.Paymob => "PaymentGateways:PaymobEnabled + Paymob:Enabled",
            PaymentGatewayType.Stripe => "Stripe:Enabled",
            _ => $"{request.Gateway}:Enabled",
        };

        return Task.FromResult(
            Result.Success(
                new PaymentGatewayToggleResponse(
                    true,
                    request.Gateway,
                    null,
                    request.Enabled,
                    currentlyEnabled,
                    configKey,
                    $"To {(request.Enabled ? "enable" : "disable")} '{request.Gateway}', "
                        + $"set '{configKey}' in appsettings.json and restart the application. "
                        + "Hot-reload support is planned for a future release.",
                    "config_change"
                )
            )
        );
    }
}
