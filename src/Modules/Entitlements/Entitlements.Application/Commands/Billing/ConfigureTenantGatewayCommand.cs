using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Core.Application.Messaging;

namespace Entitlements.Application.Commands.Billing;

/// <summary>
/// Configures or updates a tenant's custom payment gateway.
/// Credentials are AES-encrypted before storage.
/// </summary>
public record ConfigureTenantGatewayCommand(
    Guid TenantId,
    PaymentGatewayType GatewayType,
    string ApiKey,
    string SecretKey,
    string? WebhookSecret,
    string? MerchantId,
    string? DisplayLabel,
    bool IsTestMode) : ICommand<Guid>;
