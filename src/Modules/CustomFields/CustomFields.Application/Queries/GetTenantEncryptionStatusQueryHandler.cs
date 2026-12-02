using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Queries;

/// <summary>
/// Query handler returning tenant encryption health, key version, and active session status.
/// </summary>
public sealed class GetTenantEncryptionStatusQueryHandler
    : IRequestHandler<GetTenantEncryptionStatusQuery, Result<TenantEncryptionStatusDto>>
{
    private readonly ITenantEncryptionKeyRepository _keyRepo;
    private readonly IMigrationSessionRepository _sessionRepo;
    private readonly IKeyManagementProvider _keyProvider;
    private readonly ITenantInfoResolver _tenantResolver;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetTenantEncryptionStatusQueryHandler(
        ITenantEncryptionKeyRepository keyRepo,
        IMigrationSessionRepository sessionRepo,
        IKeyManagementProvider keyProvider,
        ITenantInfoResolver tenantResolver,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _keyRepo = keyRepo;
        _sessionRepo = sessionRepo;
        _keyProvider = keyProvider;
        _tenantResolver = tenantResolver;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<TenantEncryptionStatusDto>> Handle(
        GetTenantEncryptionStatusQuery request,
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
                var activeKeyId = (uint)_keyProvider.GetActiveKeyId();
                var minDec = (uint)_keyProvider.GetMinDecryptionVersion();
                var catalog = _keyProvider.GetKeyCatalog();
                var activePlatformSession = await _sessionRepo.GetActivePlatformSessionAsync(ct);

                var platformDistribution = catalog
                    .Select(k => new KeyDistributionItemDto(
                        PlatformKeyId: (uint)k.Key,
                        TenantKeyVersion: 1,
                        Count: 0,
                        IsActiveVersion: (uint)k.Key == activeKeyId
                    ))
                    .ToList();

                var platformSessionDto =
                    activePlatformSession != null ? MapSession(activePlatformSession) : null;

                return new TenantEncryptionStatusDto(
                    Id: "platform-root-keyring",
                    TenantCode: "PLATFORM_ROOT",
                    ActiveVersion: (int)activeKeyId,
                    Status: "Active",
                    ProviderType: _keyProvider.ProviderType.ToString(),
                    LastRotatedAt: null,
                    LastRotatedBy: "System Environment Configuration",
                    TotalEncryptedValues: activePlatformSession?.TotalRecords ?? 0,
                    UpToDateValues: activePlatformSession?.ProcessedRecords ?? 0,
                    OutdatedValues: activePlatformSession != null
                        ? activePlatformSession.TotalRecords
                            - activePlatformSession.ProcessedRecords
                        : 0,
                    Distribution: platformDistribution,
                    ActiveSession: platformSessionDto,
                    IsPlatformKeyring: true,
                    Algorithm: "AES-256-GCM + HKDF-SHA256",
                    MinDecryptionVersion: (int)minDec
                );
            }

            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["customFields.tenantNotFound", "Tenant not found."]
            );
        }

        var key = await _keyRepo.GetByTenantIdAsync(tenant.Id, ct);
        var activeSession = await _sessionRepo.GetActiveSessionAsync(tenant.Id, ct);
        var sessionDto = activeSession != null ? MapSession(activeSession) : null;

        if (key is null)
        {
            return new TenantEncryptionStatusDto(
                Id: string.Empty,
                TenantCode: tenant.Code,
                ActiveVersion: 0,
                Status: "NotInitialized",
                ProviderType: "None",
                LastRotatedAt: null,
                LastRotatedBy: null,
                TotalEncryptedValues: 0,
                UpToDateValues: 0,
                OutdatedValues: 0,
                Distribution: [],
                ActiveSession: sessionDto
            );
        }

        var activePlatformKey = (uint)_keyProvider.GetActiveKeyId();
        var activeTenantVer = (ushort)key.ActiveVersion;

        var distribution = new List<KeyDistributionItemDto>
        {
            new(activePlatformKey, activeTenantVer, sessionDto?.ProcessedRecords ?? 0, true),
        };

        return new TenantEncryptionStatusDto(
            Id: _idEncryption.Encrypt(key.Id),
            TenantCode: key.TenantCode,
            ActiveVersion: key.ActiveVersion,
            Status: key.Status.ToString(),
            ProviderType: key.ProviderType.ToString(),
            LastRotatedAt: key.LastRotatedAt,
            LastRotatedBy: key.LastRotatedBy,
            TotalEncryptedValues: sessionDto?.TotalRecords ?? 0,
            UpToDateValues: sessionDto?.ProcessedRecords ?? 0,
            OutdatedValues: sessionDto != null
                ? sessionDto.TotalRecords - sessionDto.ProcessedRecords
                : 0,
            Distribution: distribution,
            ActiveSession: sessionDto
        );
    }

    private MigrationSessionDto MapSession(CustomFieldMigrationSession session)
    {
        var pct =
            session.TotalRecords > 0
                ? Math.Round((double)session.ProcessedRecords / session.TotalRecords * 100, 2)
                : 0.0;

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
            ProgressPercentage: pct
        );
    }
}
