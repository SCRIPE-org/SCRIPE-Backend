using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.ConfigureTenantGateway;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing.ConfigureTenantGateway;

/// <summary>
/// Executes the business operations for processing the <see cref="ConfigureTenantGateway"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ConfigureTenantGatewayCommandHandler
    : IRequestHandler<ConfigureTenantGatewayCommand, Result<Guid>>
{
    private readonly ITenantPaymentGatewayRepository _repository;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly IIdEncryptionService _encryptionService;
    private readonly ILogger<ConfigureTenantGatewayCommandHandler> _logger;

    public ConfigureTenantGatewayCommandHandler(
        ITenantPaymentGatewayRepository repository,
        IEntitlementsUnitOfWork uow,
        IIdEncryptionService encryptionService,
        ILogger<ConfigureTenantGatewayCommandHandler> logger
    )
    {
        _repository = repository;
        _uow = uow;
        _encryptionService = encryptionService;
        _logger = logger;
    }

    public async Task<Result<Guid>> Handle(
        ConfigureTenantGatewayCommand request,
        CancellationToken ct
    )
    {
        // C-06: Block Stripe — tenants must use Stripe Connect (managed by platform).
        // Allowing tenants to configure their own Stripe keys bypasses the Connect
        // commission model entirely, causing a revenue leak.
        if (request.GatewayType == Core.Domain.Enums.PaymentGatewayType.Stripe)
        {
            _logger.LogWarning(
                "Tenant {TenantId} attempted to configure Stripe gateway directly — blocked (Connect only)",
                request.TenantId
            );
            return Result.Failure<Guid>(
                Error.Validation(
                    "Gateway.StripeReserved",
                    "Stripe is managed via Stripe Connect and cannot be configured here. "
                        + "Please configure PayPal or Paymob for your user payment gateway."
                )
            );
        }

        var existingConfigs = await _repository.GetByTenantAsync(request.TenantId, ct);
        var existingConfig = existingConfigs.FirstOrDefault(g => g.Gateway == request.GatewayType);

        var encryptedApiKey = _encryptionService.EncryptString(request.ApiKey);
        var encryptedSecretKey = _encryptionService.EncryptString(request.SecretKey);
        var encryptedWebhookSecret =
            request.WebhookSecret != null
                ? _encryptionService.EncryptString(request.WebhookSecret)
                : null;

        if (existingConfig is not null)
        {
            _logger.LogInformation(
                "Updating existing gateway {GatewayType} configuration for Tenant {TenantId}",
                request.GatewayType,
                request.TenantId
            );

            existingConfig.EncryptedApiKey = encryptedApiKey;
            existingConfig.EncryptedSecretKey = encryptedSecretKey;
            existingConfig.EncryptedWebhookSecret = encryptedWebhookSecret;
            existingConfig.MerchantId = request.MerchantId;
            existingConfig.DisplayLabel = request.DisplayLabel;
            existingConfig.IsTestMode = request.IsTestMode;

            // Need to re-verify since credentials changed
            existingConfig.IsVerified = false;

            _repository.Update(existingConfig);
            await _uow.SaveChangesAsync(ct);
            return Result<Guid>.Success(existingConfig.Id);
        }

        _logger.LogInformation(
            "Creating new gateway {GatewayType} configuration for Tenant {TenantId}",
            request.GatewayType,
            request.TenantId
        );

        var isFirstConfig = existingConfigs.Count == 0;

        var newConfig = new TenantPaymentGateway
        {
            TenantId = request.TenantId,
            Gateway = request.GatewayType,
            EncryptedApiKey = encryptedApiKey,
            EncryptedSecretKey = encryptedSecretKey,
            EncryptedWebhookSecret = encryptedWebhookSecret,
            MerchantId = request.MerchantId,
            DisplayLabel = request.DisplayLabel,
            IsTestMode = request.IsTestMode,
            IsEnabled = true,
            IsDefault = isFirstConfig,
            IsVerified = false,
        };

        await _repository.AddAsync(newConfig, ct);
        await _uow.SaveChangesAsync(ct);

        return Result<Guid>.Success(newConfig.Id);
    }
}
