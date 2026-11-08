using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Handler for <see cref="GetAccountCredentialsQuery"/>.
/// </summary>
public sealed class GetAccountCredentialsQueryHandler
    : IRequestHandler<GetAccountCredentialsQuery, Result<AccountCredentialsSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountCredentialsQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountCredentialsSliceDto>> Handle(
        GetAccountCredentialsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        if (admin is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Administrator not found.");
        }

        var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, admin.TenantId, ct);
        var creds = await _sovereignRepository.GetCredentialsAsync(adminId, admin.TenantId, ct);

        var items = creds.Select(c =>
        {
            var zones = AccountSecurityScoreHelper.ParseStringList(c.StadiumZonesJson);
            int? daysLeft = c.ExpiresAtUtc.HasValue
                ? (int)Math.Ceiling((c.ExpiresAtUtc.Value - DateTime.UtcNow).TotalDays)
                : null;
            return new AdminCredentialItemDto(
                c.Id,
                c.Category,
                c.IssuingBody,
                c.CredentialTitle,
                c.CertificateNumber,
                c.IssuedAtUtc,
                c.ExpiresAtUtc,
                daysLeft,
                c.VerificationStatus,
                c.AttachmentUrl,
                zones
            );
        }).ToList();

        var allZones = items
            .SelectMany(i => i.StadiumZones)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var qrPayload = $"SCRIPE-PASS://v3/{adminId:N}/{SovereignAccountSecurityEvaluator.HashSha256(adminId.ToString())[..16]}";

        return new AccountCredentialsSliceDto(
            items,
            secProfile.SigningKeyPublicPem,
            secProfile.DigitalSealSvg ?? string.Empty,
            !string.IsNullOrEmpty(secProfile.SigningPinHash),
            qrPayload,
            "O+",
            $"FIFA-ID-{adminId.ToString("N")[..8].ToUpperInvariant()}",
            allZones
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountSecurityQuery"/>.
/// </summary>
public sealed class GetAccountSecurityQueryHandler
    : IRequestHandler<GetAccountSecurityQuery, Result<AccountSecuritySliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly ISovereignAccountSecurityEvaluator _securityEvaluator;
    private readonly ICurrentUser _currentUser;

    public GetAccountSecurityQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        IAdminPasskeyRepository passkeyRepository,
        ISovereignAccountSecurityEvaluator securityEvaluator,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _passkeyRepository = passkeyRepository;
        _securityEvaluator = securityEvaluator;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountSecuritySliceDto>> Handle(
        GetAccountSecurityQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        if (admin is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Administrator not found.");
        }

        var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, admin.TenantId, ct);
        var passkeys = await _passkeyRepository.GetByAdminIdAsync(adminId, ct);
        var creds = await _sovereignRepository.GetCredentialsAsync(adminId, admin.TenantId, ct);
        var cidrs = AccountSecurityScoreHelper.ParseStringList(secProfile.AllowedCidrsJson);
        var checklist = AccountSecurityScoreHelper.BuildChecklist(admin, secProfile, passkeys.Count, creds.Count);
        var score = checklist.Where(c => c.Completed).Sum(c => c.Weight);
        var backupRemaining = AccountSecurityScoreHelper.ParseStringList(admin.BackupCodesJson).Count;

        return new AccountSecuritySliceDto(
            admin.IsTwoFactorEnabled,
            backupRemaining,
            secProfile.TravelShieldEnabled,
            secProfile.TravelShieldExpiresAtUtc,
            cidrs,
            !string.IsNullOrEmpty(secProfile.DuressPinHash),
            _securityEvaluator.GetSudoExpirationUtc(adminId),
            score,
            passkeys.Count,
            checklist
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountSessionsQuery"/>.
/// </summary>
public sealed class GetAccountSessionsQueryHandler
    : IRequestHandler<GetAccountSessionsQuery, Result<AccountSessionsSliceDto>>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountSessionsQueryHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IAdminRepository adminRepository,
        ICurrentUser currentUser
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _adminRepository = adminRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountSessionsSliceDto>> Handle(
        GetAccountSessionsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        var activeTokens = await _refreshTokenRepository.GetActiveByAdminIdAsync(adminId, ct);
        var tenantLocation = admin?.Tenant?.Address ?? admin?.Tenant?.CountryCode ?? "UTC";

        var nodes = activeTokens
            .Take(10)
            .Select((token, idx) => new AccountSessionNodeDto(
                token.Id,
                string.IsNullOrWhiteSpace(token.DeviceInfo) ? $"Session #{idx + 1}" : token.DeviceInfo,
                string.IsNullOrWhiteSpace(token.DeviceInfo) ? "Web Session" : token.DeviceInfo,
                token.IpAddress ?? string.Empty,
                tenantLocation,
                "Verified Network",
                30.0444,
                31.2357,
                idx == 0,
                false,
                12,
                token.CreatedAt,
                token.CreatedAt
            ))
            .ToList();

        var pairingToken = $"SCRIPE-COACH-PAIR://{adminId:N}/{DateTime.UtcNow.Ticks:X}";
        return new AccountSessionsSliceDto(
            nodes,
            pairingToken,
            DateTime.UtcNow.AddMinutes(5),
            nodes.Any(n => n.IsImpossibleTravelAnomaly)
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountDevicesQuery"/>.
/// </summary>
public sealed class GetAccountDevicesQueryHandler
    : IRequestHandler<GetAccountDevicesQuery, Result<AccountDevicesSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountDevicesQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountDevicesSliceDto>> Handle(
        GetAccountDevicesQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        var devices = await _sovereignRepository.GetDevicesAsync(adminId, admin?.TenantId, ct);

        var items = devices.Select(d => new AdminDeviceItemDto(
            d.Id,
            d.DeviceName,
            d.DeviceCategory,
            d.PlatformOs,
            d.HardwareFingerprint,
            d.PostureScore,
            d.IsTrusted,
            d.LastOfflineSyncAtUtc,
            AccountSecurityScoreHelper.ParseStringList(d.OfflinePackagesJson)
        )).ToList();

        return new AccountDevicesSliceDto(
            items,
            items.Count(i => i.DeviceCategory == "PitchTablet"),
            items.Count(i => i.DeviceCategory == "WearableBridge"),
            "AES-256-GCM",
            items.Count > 0 ? items.Max(i => i.LastOfflineSyncAtUtc) : null
        );
    }
}
