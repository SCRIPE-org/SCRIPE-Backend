using System.Security.Cryptography;
using Core.Application.Abstractions;
using Core.Application.Common;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Services;

/// <summary>
/// Service implementing <see cref="ITenantCryptographicProvisioner"/> to automatically provision
/// a dedicated, unique cryptographic key for every tenant upon registration or creation.
/// </summary>
public sealed class TenantCryptographicProvisioner : ITenantCryptographicProvisioner
{
    private readonly ITenantEncryptionKeyRepository _keyRepo;
    private readonly IFieldEncryptionService _encryptionService;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ILogger<TenantCryptographicProvisioner> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TenantCryptographicProvisioner"/> class.
    /// </summary>
    /// <param name="keyRepo">The tenant encryption key repository.</param>
    /// <param name="encryptionService">The authenticated envelope encryption service.</param>
    /// <param name="unitOfWork">The custom fields unit of work for database transactions.</param>
    /// <param name="logger">Structured logger instance.</param>
    public TenantCryptographicProvisioner(
        ITenantEncryptionKeyRepository keyRepo,
        IFieldEncryptionService encryptionService,
        ICustomFieldsUnitOfWork unitOfWork,
        ILogger<TenantCryptographicProvisioner> logger
    )
    {
        _keyRepo = keyRepo;
        _encryptionService = encryptionService;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<Result> ProvisionTenantKeyAsync(
        Guid tenantId,
        string tenantCode,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty)
        {
            return Error.Validation("INVALID_TENANT_ID", "Tenant ID cannot be empty.");
        }

        try
        {
            var existing = await _keyRepo.GetByTenantIdAsync(tenantId, ct);
            if (
                existing != null
                && existing.Status == EncryptionKeyStatus.Active
                && !string.IsNullOrEmpty(existing.EncryptedTenantSecret)
            )
            {
                _logger.LogInformation(
                    "Tenant encryption key already active for tenant {TenantId} ({TenantCode}). Skipping provisioning.",
                    tenantId,
                    tenantCode
                );
                return Result.Success();
            }

            var rawSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            var encryptedSecret = _encryptionService.EncryptTenantSecret(rawSecret);

            if (existing is null)
            {
                var newKey = new CustomFieldTenantEncryptionKey
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    TenantCode = !string.IsNullOrWhiteSpace(tenantCode)
                        ? tenantCode.ToUpperInvariant()
                        : "TENANT",
                    ActiveVersion = 1,
                    EncryptedTenantSecret = encryptedSecret,
                    Status = EncryptionKeyStatus.Active,
                    ProviderType = KeyManagementProviderType.Local,
                    LastRotatedAt = DateTime.UtcNow,
                    LastRotatedBy = "System Provisioner",
                };

                await _keyRepo.AddAsync(newKey, ct);
            }
            else
            {
                existing.EncryptedTenantSecret = encryptedSecret;
                existing.Status = EncryptionKeyStatus.Active;
                existing.LastRotatedAt = DateTime.UtcNow;
                existing.LastRotatedBy = "System Provisioner";
                _keyRepo.Update(existing);
            }

            await _unitOfWork.SaveChangesAsync(ct);
            _logger.LogInformation(
                "Successfully provisioned dedicated cryptographic key for tenant {TenantId} ({TenantCode}).",
                tenantId,
                tenantCode
            );
            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to automatically provision cryptographic key for tenant {TenantId} ({TenantCode}).",
                tenantId,
                tenantCode
            );
            return Error.Problem(
                "tenant.cryptoProvisionFailed",
                $"Failed to provision cryptographic key: {ex.Message}"
            );
        }
    }
}
