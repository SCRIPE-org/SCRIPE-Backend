using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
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
        ILocalizer localizer)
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
        CancellationToken ct)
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
            return Error.NotFound(ErrorCodes.NotFound, _l["customFields.tenantNotFound", "Tenant not found."]);
        }

        var key = await _keyRepo.GetByTenantIdAsync(tenant.Id, ct);
        var activeSession = await _sessionRepo.GetActiveSessionAsync(tenant.Id, ct);

        MigrationSessionDto? sessionDto = null;
        if (activeSession is not null)
        {
            var pct = activeSession.TotalRecords > 0
                ? Math.Round((double)activeSession.ProcessedRecords / activeSession.TotalRecords * 100, 2)
                : 0.0;

            sessionDto = new MigrationSessionDto(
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
                ProgressPercentage: pct);
        }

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
                ActiveSession: sessionDto);
        }

        var activePlatformKey = (uint)_keyProvider.GetActiveKeyId();
        var activeTenantVer = (ushort)key.ActiveVersion;

        var distribution = new List<KeyDistributionItemDto>
        {
            new(activePlatformKey, activeTenantVer, sessionDto?.ProcessedRecords ?? 0, true)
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
            OutdatedValues: sessionDto != null ? sessionDto.TotalRecords - sessionDto.ProcessedRecords : 0,
            Distribution: distribution,
            ActiveSession: sessionDto);
    }
}
