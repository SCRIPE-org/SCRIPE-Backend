using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.VerifyTenantGateway;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing.VerifyTenantGateway;

/// <summary>
/// Executes the business operations for processing the <see cref="VerifyTenantGateway"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class VerifyTenantGatewayCommandHandler
    : IRequestHandler<VerifyTenantGatewayCommand, Result<bool>>
{
    private readonly ITenantPaymentGatewayRepository _repository;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly IPaymentGatewayResolver _gatewayResolver;
    private readonly ITenantPaymentGatewayContext _tenantGatewayContext;
    private readonly IIdEncryptionService _encryptionService;
    private readonly ILogger<VerifyTenantGatewayCommandHandler> _logger;

    public VerifyTenantGatewayCommandHandler(
        ITenantPaymentGatewayRepository repository,
        IEntitlementsUnitOfWork uow,
        IPaymentGatewayResolver gatewayResolver,
        ITenantPaymentGatewayContext tenantGatewayContext,
        IIdEncryptionService encryptionService,
        ILogger<VerifyTenantGatewayCommandHandler> logger
    )
    {
        _repository = repository;
        _uow = uow;
        _gatewayResolver = gatewayResolver;
        _tenantGatewayContext = tenantGatewayContext;
        _encryptionService = encryptionService;
        _logger = logger;
    }

    public async Task<Result<bool>> Handle(VerifyTenantGatewayCommand request, CancellationToken ct)
    {
        var existingConfigs = await _repository.GetByTenantAsync(request.TenantId, ct);
        var existingConfig = existingConfigs.FirstOrDefault(g => g.Gateway == request.GatewayType);

        if (existingConfig is null)
            return Error.NotFound("Gateway configuration not found.");

        try
        {
            // Decrypt credentials
            var decryptedApiKey = !string.IsNullOrEmpty(existingConfig.EncryptedApiKey)
                ? _encryptionService.DecryptString(existingConfig.EncryptedApiKey)
                : string.Empty;
            var decryptedSecretKey = !string.IsNullOrEmpty(existingConfig.EncryptedSecretKey)
                ? _encryptionService.DecryptString(existingConfig.EncryptedSecretKey)
                : string.Empty;
            var decryptedWebhookSecret = !string.IsNullOrEmpty(
                existingConfig.EncryptedWebhookSecret
            )
                ? _encryptionService.DecryptString(existingConfig.EncryptedWebhookSecret)
                : string.Empty;

            // Set override for the current request scope
            _tenantGatewayContext.SetOverride(
                existingConfig.Gateway,
                decryptedApiKey,
                decryptedSecretKey,
                decryptedWebhookSecret
            );

            var gateway = _gatewayResolver.Resolve(existingConfig.Gateway);

            var isVerified = await gateway.VerifyConnectionAsync(ct);

            if (isVerified)
            {
                existingConfig.IsVerified = true;
                _repository.Update(existingConfig);
                await _uow.SaveChangesAsync(ct);
            }

            return Result<bool>.Success(isVerified);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to verify gateway connection for tenant {TenantId}: {Message}",
                request.TenantId,
                ex.Message
            );
            return Result<bool>.Success(false);
        }
        finally
        {
            _tenantGatewayContext.Clear();
        }
    }
}
