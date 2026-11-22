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
/// Handler for rotating a tenant's encryption key and staging a rewrap session.
/// </summary>
public sealed class RotateTenantEncryptionKeyCommandHandler
    : IRequestHandler<RotateTenantEncryptionKeyCommand, Result<MigrationSessionDto>>
{
    private readonly ITenantEncryptionKeyRepository _keyRepo;
    private readonly IMigrationSessionRepository _sessionRepo;
    private readonly IFieldEncryptionService _encryptionService;
    private readonly IKeyManagementProvider _keyProvider;
    private readonly ITenantInfoResolver _tenantResolver;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public RotateTenantEncryptionKeyCommandHandler(
        ITenantEncryptionKeyRepository keyRepo,
        IMigrationSessionRepository sessionRepo,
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
        _sessionRepo = sessionRepo;
        _encryptionService = encryptionService;
        _keyProvider = keyProvider;
        _tenantResolver = tenantResolver;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result<MigrationSessionDto>> Handle(
        RotateTenantEncryptionKeyCommand request,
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
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["customFields.tenantNotFound", "Tenant not found."]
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

        var currentKey = await _keyRepo.GetByTenantIdAsync(tenant.Id, ct);
        if (currentKey is null || currentKey.Status != EncryptionKeyStatus.Active)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l[
                    "customFields.keyNotInitialized",
                    "Tenant key is not active or initialized. Initialize first."
                ]
            );
        }

        var activeSession = await _sessionRepo.GetActiveSessionAsync(tenant.Id, ct);
        if (activeSession is not null)
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l[
                    "customFields.sessionInProgress",
                    "A rewrap migration session is already running for this tenant."
                ]
            );
        }

        var oldVersion = currentKey.ActiveVersion;
        var newVersion = oldVersion + 1;
        var rawSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var encryptedSecret = _encryptionService.EncryptTenantSecret(rawSecret);

        currentKey.ActiveVersion = newVersion;
        currentKey.EncryptedTenantSecret = encryptedSecret;
        currentKey.LastRotatedAt = DateTime.UtcNow;
        currentKey.LastRotatedBy = _currentUser.Username ?? "System";
        _keyRepo.Update(currentKey);

        var platformKeyId = _keyProvider.GetActiveKeyId();
        var session = new CustomFieldMigrationSession
        {
            TenantId = tenant.Id,
            TenantCode = tenant.Code,
            FromPlatformKeyId = platformKeyId,
            ToPlatformKeyId = platformKeyId,
            FromTenantVersion = oldVersion,
            ToTenantVersion = newVersion,
            Status = MigrationSessionStatus.Pending,
            StartedAt = DateTime.UtcNow,
        };
        await _sessionRepo.AddAsync(session, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return new MigrationSessionDto(
            Id: _idEncryption.Encrypt(session.Id),
            FromPlatformKeyId: (uint)session.FromPlatformKeyId,
            ToPlatformKeyId: (uint)session.ToPlatformKeyId,
            FromTenantVersion: (ushort)session.FromTenantVersion,
            ToTenantVersion: (ushort)session.ToTenantVersion,
            TotalRecords: session.TotalRecords,
            ProcessedRecords: session.ProcessedRecords,
            FailedRecords: session.FailedRecords,
            Status: session.Status.ToString(),
            StartedAt: session.StartedAt,
            CompletedAt: session.CompletedAt,
            ErrorMessage: session.ErrorMessage,
            ProgressPercentage: 0.0
        );
    }
}
