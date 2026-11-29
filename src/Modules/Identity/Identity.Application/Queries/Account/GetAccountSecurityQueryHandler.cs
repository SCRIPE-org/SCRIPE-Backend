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
using Microsoft.Extensions.Logging;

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
    private readonly IIdentityProviderRepository? _idpRepository;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IExternalLoginRepository? _externalLoginRepository;
    private readonly IDownloadService? _downloadService;
    private readonly ILogger<GetAccountSecurityQueryHandler>? _logger;
    private readonly ISecurityPolicyService? _securityPolicyService;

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
        IFeatureChecker? featureChecker = null,
        IIdentityProviderRepository? idpRepository = null,
        ITenantRepository? tenantRepository = null,
        IExternalLoginRepository? externalLoginRepository = null,
        IDownloadService? downloadService = null,
        ILogger<GetAccountSecurityQueryHandler>? logger = null,
        ISecurityPolicyService? securityPolicyService = null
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
        _idpRepository = idpRepository;
        _tenantRepository = tenantRepository;
        _externalLoginRepository = externalLoginRepository;
        _downloadService = downloadService;
        _logger = logger;
        _securityPolicyService = securityPolicyService;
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
        var passwordPolicy = _securityPolicyService is not null
            ? await _securityPolicyService.GetPasswordPolicyAsync(admin.TenantId, ct)
            : null;
        var effectiveExpiryDays = passwordPolicy?.ExpiryDays;
        var score = GetAccountContextQueryHandler.ComputeSecurityScore(
            admin,
            passkeys.Count,
            backupCodesRemaining,
            effectiveExpiryDays
        );

        bool isPasswordExpired =
            admin.PasswordLastChanged.HasValue
            && effectiveExpiryDays is > 0
            && (DateTime.UtcNow - admin.PasswordLastChanged.Value).TotalDays
                > effectiveExpiryDays.Value;
        int? daysUntilExpiry =
            admin.PasswordLastChanged.HasValue && effectiveExpiryDays is > 0
                ? Math.Max(
                    0,
                    effectiveExpiryDays.Value
                        - (int)(DateTime.UtcNow - admin.PasswordLastChanged.Value).TotalDays
                )
                : null;

        var isPlatformAdmin = !admin.TenantId.HasValue || admin.TenantId.Value == Guid.Empty;
        var (isTwoFactorFeatureEnabled, isSsoFeatureEnabled, isSecurityPageEnabled) =
            await AccountFeatureGateEvaluator.ResolveSecurityFeatureFlagsAsync(
                isPlatformAdmin,
                admin.TenantId,
                _featureChecker,
                ct
            );

        IReadOnlyList<AvailableSsoProviderDto> availableSso = [];
        if (
            isSsoFeatureEnabled
            && _idpRepository is not null
            && _tenantRepository is not null
            && _externalLoginRepository is not null
            && _downloadService is not null
        )
        {
            availableSso = await AccountSsoProviderResolver.ResolveAsync(
                adminId,
                admin.TenantId,
                _idpRepository,
                _tenantRepository,
                _externalLoginRepository,
                _idEncryption,
                _downloadService,
                (ILogger?)_logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance,
                ct
            );
        }

        return new AccountSecurityDto(
            score,
            admin.IsTwoFactorEnabled,
            backupCodesRemaining,
            admin.PasswordLastChanged,
            isPasswordExpired || daysUntilExpiry == 0,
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
            isSecurityPageEnabled,
            availableSso,
            passwordPolicy
        );
    }
}
