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
/// Handler to manually trigger or resume a tenant rewrap migration session.
/// </summary>
public sealed class StartTenantRewrapMigrationCommandHandler
    : IRequestHandler<StartTenantRewrapMigrationCommand, Result<MigrationSessionDto>>
{
    private readonly ITenantEncryptionKeyRepository _keyRepo;
    private readonly IMigrationSessionRepository _sessionRepo;
    private readonly IKeyManagementProvider _keyProvider;
    private readonly ITenantInfoResolver _tenantResolver;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public StartTenantRewrapMigrationCommandHandler(
        ITenantEncryptionKeyRepository keyRepo,
        IMigrationSessionRepository sessionRepo,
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
        _keyProvider = keyProvider;
        _tenantResolver = tenantResolver;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result<MigrationSessionDto>> Handle(
        StartTenantRewrapMigrationCommand request,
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
            if (_currentUser.IsSuperAdmin)
            {
                var clusterCmd = new StartClusterRewrapMigrationCommand(
                    null,
                    request.BatchSize,
                    request.ThrottleDelayMs
                );
                var clusterHandler = new StartClusterRewrapMigrationCommandHandler(
                    _sessionRepo,
                    _keyProvider,
                    _currentUser,
                    _idEncryption,
                    _unitOfWork,
                    _l
                );
                return await clusterHandler.Handle(clusterCmd, ct);
            }

            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["customFields.tenantNotFound", "Tenant not found."]
            );
        }

        var currentKey = await _keyRepo.GetByTenantIdAsync(tenant.Id, ct);
        if (currentKey is null || currentKey.Status != EncryptionKeyStatus.Active)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["customFields.keyNotInitialized", "Tenant key is not active or initialized."]
            );
        }

        var activeSession = await _sessionRepo.GetActiveSessionAsync(tenant.Id, ct);
        if (activeSession is null)
        {
            var platformKeyId = _keyProvider.GetActiveKeyId();
            activeSession = new CustomFieldMigrationSession
            {
                TenantId = tenant.Id,
                TenantCode = tenant.Code,
                FromPlatformKeyId = platformKeyId,
                ToPlatformKeyId = platformKeyId,
                FromTenantVersion = currentKey.ActiveVersion > 1 ? currentKey.ActiveVersion - 1 : 1,
                ToTenantVersion = currentKey.ActiveVersion,
                Status = MigrationSessionStatus.Pending,
                StartedAt = DateTime.UtcNow,
            };
            await _sessionRepo.AddAsync(activeSession, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        var pct =
            activeSession.TotalRecords > 0
                ? Math.Round(
                    (double)activeSession.ProcessedRecords / activeSession.TotalRecords * 100,
                    2
                )
                : 0.0;

        return new MigrationSessionDto(
            Id: _idEncryption.Encrypt(activeSession.Id),
            FromPlatformKeyId: (uint)activeSession.FromPlatformKeyId,
            ToPlatformKeyId: (uint)activeSession.ToPlatformKeyId,
            FromTenantVersion: (ushort)activeSession.FromTenantVersion,
            ToTenantVersion: (ushort)activeSession.ToTenantVersion,
            TotalRecords: activeSession.TotalRecords,
            ProcessedRecords: activeSession.ProcessedRecords,
            FailedRecords: activeSession.FailedRecords,
            Status: activeSession.Status.ToString(),
            StartedAt: activeSession.StartedAt,
            CompletedAt: activeSession.CompletedAt,
            ErrorMessage: activeSession.ErrorMessage,
            ProgressPercentage: pct
        );
    }
}
