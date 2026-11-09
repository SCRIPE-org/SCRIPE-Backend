using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Billing.ConfigureTenantGateway;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.Billing.ConfigureTenantGateway;

/// <summary>
/// Configures or updates a tenant's custom payment gateway.
/// Credentials are AES-encrypted before storage.
///
/// Implements <see cref="IHasRestrictableFields"/> so
/// <see cref="Core.Application.Behaviors.FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// rejects the whole write when the caller has any of <see cref="ApiKey"/>, <see cref="SecretKey"/>,
/// <see cref="WebhookSecret"/>, <see cref="MerchantId"/>, <see cref="DisplayLabel"/>, or
/// <see cref="IsTestMode"/> restricted for the <c>tenantpaymentgateways</c> resource -- the P0 named
/// in <c>SCRIPE_FieldLevelSecurity_Write_Path_Finding.md</c> §10 (live payment-gateway secrets
/// writable by a caller forbidden to read them back).
/// </summary>
public sealed record ConfigureTenantGatewayCommand(
    Guid TenantId,
    PaymentGatewayType GatewayType,
    string ApiKey,
    string SecretKey,
    string? WebhookSecret,
    string? MerchantId,
    string? DisplayLabel,
    bool IsTestMode
) : ICommand<Guid>, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Resource key for FLS resolution -- matches
    /// <c>RestrictedFieldsAuthorizationFilter</c>'s fallback derivation for
    /// <c>TenantPaymentGatewaysController</c> (no <c>[Resource]</c> attribute present on that
    /// controller): the route-resolved controller name, <c>TenantPaymentGateways</c>, lowercased.
    /// </summary>
    public string RestrictableResource => "tenantpaymentgateways";
}
