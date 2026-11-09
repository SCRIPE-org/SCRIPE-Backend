using System.Security.Cryptography;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for initializing a new tenant root encryption key.
/// </summary>
public sealed class InitializeTenantEncryptionKeyCommandHandler
    : IRequestHandler<InitializeTenantEncryptionKeyCommand, Result<TenantEncryptionStatusDto>>
{
    private readonly ITenantEncryptionKeyRepository _keyRepo;
    private readonly IFieldEncryptionService _encryptionService;
    private readonly IKeyManagementProvider _keyProvider;
    private readonly ITenantInfoResolver _tenantResolver;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public InitializeTenantEncryptionKeyCommandHandler(
        ITenantEncryptionKeyRepository keyRepo,
        IFieldEncryptionService encryptionService,
        IKeyManagementProvider keyProvider,
        ITenantInfoResolver tenantResolver,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _keyRepo = keyRepo;
        _encryptionService = encryptionService;
        _keyProvider = keyProvider;
        _tenantResolver = tenantResolver;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result<TenantEncryptionStatusDto>> Handle(
        InitializeTenantEncryptionKeyCommand request,
        CancellationToken ct
    )
    {
        TenantBasicInfo? tenant = null;

        if (!string.IsNullOrWhiteSpace(request.TenantCode))
        {
            tenant = await _tenantResolver.GetByCodeAsync(request.TenantCode, ct);
        }
        else if (_currentUser.EffectiveTenantId.HasValue)
        {
            tenant = await _tenantResolver.GetByIdAsync(_currentUser.EffectiveTenantId.Value, ct);
        }

        if (tenant is null)
        {
            return Error.Validation(
                "TENANT_CONTEXT_REQUIRED",
                _l[
                    "customFields.tenantContextRequiredForInitialization",
                    "Tenant context is required to initialize a tenant cryptographic key. Please switch to a specific tenant."
                ]
            );
        }

        if (
            _currentUser.EffectiveTenantId.HasValue
            && _currentUser.EffectiveTenantId.Value != tenant.Id
            && !_currentUser.IsSuperAdmin
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["customFields.cannotManageOtherTenantKey", "Access denied."]
            );
        }

        var existing = await _keyRepo.GetByTenantIdAsync(tenant.Id, ct);
        if (existing is not null && existing.Status == EncryptionKeyStatus.Active)
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l[
                    "customFields.keyAlreadyInitialized",
                    "Tenant encryption key is already initialized and active. Use rotate instead."
                ]
            );
        }

        var rawSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var encryptedSecret = _encryptionService.EncryptTenantSecret(rawSecret);

        if (existing is null)
        {
            existing = new CustomFieldTenantEncryptionKey
            {
                TenantId = tenant.Id,
                TenantCode = tenant.Code,
                ActiveVersion = 1,
                EncryptedTenantSecret = encryptedSecret,
                Status = EncryptionKeyStatus.Active,
                ProviderType = KeyManagementProviderType.Local,
                LastRotatedAt = DateTime.UtcNow,
                LastRotatedBy = _currentUser.Username ?? "System",
            };
            await _keyRepo.AddAsync(existing, ct);
        }
        else
        {
            existing.ActiveVersion = 1;
            existing.EncryptedTenantSecret = encryptedSecret;
            existing.Status = EncryptionKeyStatus.Active;
            existing.LastRotatedAt = DateTime.UtcNow;
            existing.LastRotatedBy = _currentUser.Username ?? "System";
            _keyRepo.Update(existing);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        var dto = new TenantEncryptionStatusDto(
            Id: _idEncryption.Encrypt(existing.Id),
            TenantCode: existing.TenantCode,
            ActiveVersion: existing.ActiveVersion,
            Status: existing.Status.ToString(),
            ProviderType: existing.ProviderType.ToString(),
            LastRotatedAt: existing.LastRotatedAt,
            LastRotatedBy: existing.LastRotatedBy,
            TotalEncryptedValues: 0,
            UpToDateValues: 0,
            OutdatedValues: 0,
            Distribution: [],
            ActiveSession: null
        );

        return dto;
    }
}
