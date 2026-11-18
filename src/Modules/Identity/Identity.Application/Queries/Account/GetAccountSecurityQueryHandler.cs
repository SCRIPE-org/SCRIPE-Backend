using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountSecurityQuery"/>.
/// Reads password, 2FA, passkey, Sudo, and CIDR allowlist posture without mutating persistence.
/// </summary>
public sealed class GetAccountSecurityQueryHandler
    : IRequestHandler<GetAccountSecurityQuery, Result<AccountSecurityDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminRepository _adminRepository;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ISovereignAccountSecurityEvaluator _securityEvaluator;
    private readonly ISudoService _sudoService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker? _featureChecker;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountSecurityQueryHandler"/>.
    /// </summary>
    public GetAccountSecurityQueryHandler(
        ICurrentUser currentUser,
        IAdminRepository adminRepository,
        IAdminPasskeyRepository passkeyRepository,
        ISovereignAccountRepository sovereignRepository,
        ISovereignAccountSecurityEvaluator securityEvaluator,
        ISudoService sudoService,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IFeatureChecker? featureChecker = null
    )
    {
        _currentUser = currentUser;
        _adminRepository = adminRepository;
        _passkeyRepository = passkeyRepository;
        _sovereignRepository = sovereignRepository;
        _securityEvaluator = securityEvaluator;
        _sudoService = sudoService;
        _idEncryption = idEncryption;
        _l = localizer;
        _featureChecker = featureChecker;
    }

    /// <summary>
    /// Returns the administrator's current security posture and optimistic concurrency token.
    /// </summary>
    public async Task<Result<AccountSecurityDto>> Handle(
        GetAccountSecurityQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        if (admin is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var secProfile = await _sovereignRepository.GetSecurityProfileReadOnlyAsync(adminId, ct);

        var passkeys = (await _passkeyRepository.GetByAdminIdAsync(adminId, ct)) ?? [];
        var passkeyDtos = passkeys
            .Select(p => new PasskeyListResponse(
                _idEncryption.Encrypt(p.Id),
                p.DeviceName,
                p.CredentialId.Length > 8 ? p.CredentialId[..8] + "..." : p.CredentialId,
                p.CreatedAt,
                p.LastUsedAt,
                p.Transports,
                p.IsDiscoverable,
                p.Aaguid
            ))
            .ToList();

        var backupCodesRemaining = 0;
        if (admin.IsTwoFactorEnabled && !string.IsNullOrEmpty(admin.BackupCodesJson))
        {
            try
            {
                var codes = JsonSerializer.Deserialize<List<string>>(admin.BackupCodesJson);
                backupCodesRemaining = codes?.Count ?? 0;
            }
            catch (JsonException)
            {
                backupCodesRemaining = 0;
            }
        }

        List<string> cidrs = ["0.0.0.0/0"];
        if (!string.IsNullOrWhiteSpace(secProfile?.AllowedCidrsJson))
        {
            try
            {
                cidrs =
                    JsonSerializer.Deserialize<List<string>>(secProfile.AllowedCidrsJson)
                    ?? ["0.0.0.0/0"];
            }
            catch (JsonException) { }
        }

        var sudoStatus = await _sudoService.GetStatusAsync(adminId, ct);
        var (ipAllowed, _) = await _securityEvaluator.EvaluateIpAllowlistAsync(
            adminId,
            _currentUser.IpAddress,
            ct
        );
        var score = GetAccountContextQueryHandler.ComputeSecurityScore(
            admin,
            passkeys.Count,
            backupCodesRemaining
        );

        int? daysUntilExpiry = admin.PasswordLastChanged.HasValue
            ? Math.Max(0, 90 - (int)(DateTime.UtcNow - admin.PasswordLastChanged.Value).TotalDays)
            : null;

        var isPlatformAdmin = !admin.TenantId.HasValue || admin.TenantId.Value == Guid.Empty;
        var configuredExternalIdpCount = 0;
        if (isPlatformAdmin)
        {
            var idps = await _sovereignRepository.GetIdentityProvidersWithLinksAsync(
                adminId,
                null,
                ct
            );
            configuredExternalIdpCount = idps?.Count ?? 0;
        }

        var (isTwoFactorFeatureEnabled, isSsoFeatureEnabled, isSecurityPageEnabled) =
            await AccountFeatureGateEvaluator.ResolveSecurityFeatureFlagsAsync(
                isPlatformAdmin,
                configuredExternalIdpCount,
                admin.TenantId,
                _featureChecker,
                ct
            );

        return new AccountSecurityDto(
            score,
            admin.IsTwoFactorEnabled,
            backupCodesRemaining,
            admin.PasswordLastChanged,
            daysUntilExpiry == 0,
            daysUntilExpiry,
            passkeyDtos,
            sudoStatus.IsActive,
            sudoStatus.ExpiresAtUtc,
            cidrs,
            _currentUser.IpAddress ?? "unknown",
            ipAllowed,
            secProfile?.RowVersion,
            sudoStatus.MethodUsed,
            sudoStatus.MandatoryFactorPolicy,
            sudoStatus.AvailableMethods,
            isTwoFactorFeatureEnabled,
            isSsoFeatureEnabled,
            isSecurityPageEnabled
        );
    }
}
