using System.Text.Json;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountContextQuery"/>.
/// </summary>
public sealed class GetAccountContextQueryHandler
    : IRequestHandler<GetAccountContextQuery, Result<AccountContextDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ISovereignAccountSecurityEvaluator _securityEvaluator;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountContextQueryHandler"/>.
    /// </summary>
    public GetAccountContextQueryHandler(
        ICurrentUser currentUser,
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IAdminPasskeyRepository passkeyRepository,
        ISovereignAccountRepository sovereignRepository,
        ISovereignAccountSecurityEvaluator securityEvaluator,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _passkeyRepository = passkeyRepository;
        _sovereignRepository = sovereignRepository;
        _securityEvaluator = securityEvaluator;
        _mapper = mapper;
        _l = localizer;
    }

    /// <summary>
    /// Returns aggregated account context, telemetry HUD, and regional workstation preferences without mutating persistence.
    /// </summary>
    public async Task<Result<AccountContextDto>> Handle(
        GetAccountContextQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (admin is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var mapped = _mapper.Map<AdminResponse>(admin);
        var sessions = (await _refreshTokenRepository.GetActiveByAdminIdAsync(adminId, ct)) ?? [];
        var passkeys = (await _passkeyRepository.GetByAdminIdAsync(adminId, ct)) ?? [];
        var secProfile = await _sovereignRepository.GetSecurityProfileReadOnlyAsync(adminId, ct);
        var pref = await _sovereignRepository.GetPreferenceReadOnlyAsync(adminId, ct);

        int? backupCodesRemaining = null;
        if (admin.IsTwoFactorEnabled && !string.IsNullOrEmpty(admin.BackupCodesJson))
        {
            var codes = JsonSerializer.Deserialize<List<string>>(admin.BackupCodesJson);
            backupCodesRemaining = codes?.Count ?? 0;
        }

        var score = ComputeSecurityScore(admin, passkeys.Count, backupCodesRemaining);
        var tierLabel =
            score >= 90 ? "Zero-Trust Sovereign"
            : score >= 75 ? "Hardened Enterprise"
            : "Standard Protected";
        var (sudoActive, sudoExpiresAt) = _securityEvaluator.GetSudoElevationStatus(adminId);

        var hud = new AccountTelemetryHudDto(
            score,
            tierLabel,
            sudoActive,
            sudoExpiresAt,
            Math.Max(1, sessions.Count),
            passkeys.Count,
            admin.IsTwoFactorEnabled,
            mapped.EditionName,
            mapped.ActiveBranchName,
            admin.IsAvailableForOperations,
            secProfile?.SupportVerificationPin ?? "842-910"
        );

        var enrichedAdmin = mapped with
        {
            BackupCodesRemaining = backupCodesRemaining,
            SecurityScore = score,
        };

        return new AccountContextDto(
            enrichedAdmin,
            hud,
            pref?.ThemeMode ?? "dark",
            pref?.AccentHue ?? "lime",
            pref?.InterfaceDensity ?? "comfortable",
            pref?.PrivacyBlurEnabled ?? false,
            pref?.LanguageCode ?? "en",
            pref?.OperatingTimezone ?? "Africa/Cairo",
            pref?.NumeralSystem ?? "latn"
        );
    }

    internal static int ComputeSecurityScore(
        Identity.Domain.Entities.Admin admin,
        int passkeysCount,
        int? backupCodesRemaining
    )
    {
        var score = 30;
        if (admin.IsTwoFactorEnabled)
            score += 30;
        if (passkeysCount > 0)
            score += 25;
        if ((backupCodesRemaining ?? 0) >= 4)
            score += 10;
        if (
            admin.PasswordLastChanged.HasValue
            && (DateTime.UtcNow - admin.PasswordLastChanged.Value).TotalDays <= 90
        )
        {
            score += 5;
        }
        return Math.Clamp(score, 35, 100);
    }
}
