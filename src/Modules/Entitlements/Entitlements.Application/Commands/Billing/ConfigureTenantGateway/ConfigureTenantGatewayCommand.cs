using Entitlements.Application.Commands.Billing.ConfigureTenantGateway;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Billing.ConfigureTenantGateway;

/// <summary>
/// Configures or updates a tenant's custom payment gateway.
/// Credentials are AES-encrypted before storage.
/// </summary>
public sealed record ConfigureTenantGatewayCommand(
    Guid TenantId,
    PaymentGatewayType GatewayType,
    string ApiKey,
    string SecretKey,
    string? WebhookSecret,
    string? MerchantId,
    string? DisplayLabel,
    bool IsTestMode) : ICommand<Guid>;
