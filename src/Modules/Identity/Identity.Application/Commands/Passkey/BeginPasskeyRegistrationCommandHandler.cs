using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Begin passkey registration — generates a challenge and returns
/// <c>PublicKeyCredentialCreationOptions</c> for <c>navigator.credentials.create()</c>.
/// </summary>
public sealed class BeginPasskeyRegistrationHandler
    : IRequestHandler<BeginPasskeyRegistrationCommand, Result<PasskeyRegistrationOptions>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminRepository _adminRepository;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly IWebAuthnChallengeRepository _challengeRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IWebAuthnService _webAuthnService;
    private readonly ILogger<BeginPasskeyRegistrationHandler> _logger;
    private readonly IMemoryCache? _cache;
    private readonly IDistributedCache? _distributedCache;
    private readonly ISudoService? _sudoService;
    private readonly ILocalizer? _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="BeginPasskeyRegistrationHandler"/> class.
    /// </summary>
    public BeginPasskeyRegistrationHandler(
        ICurrentUser currentUser,
        IAdminRepository adminRepository,
        IAdminPasskeyRepository passkeyRepository,
        IWebAuthnChallengeRepository challengeRepository,
        IIdentityUnitOfWork unitOfWork,
        IWebAuthnService webAuthnService,
        ILogger<BeginPasskeyRegistrationHandler> logger,
        IMemoryCache? cache = null,
        IDistributedCache? distributedCache = null,
        ISudoService? sudoService = null,
        ILocalizer? localizer = null
    )
    {
        _currentUser = currentUser;
        _adminRepository = adminRepository;
        _passkeyRepository = passkeyRepository;
        _challengeRepository = challengeRepository;
        _unitOfWork = unitOfWork;
        _webAuthnService = webAuthnService;
        _logger = logger;
        _cache = cache;
        _distributedCache = distributedCache;
        _sudoService = sudoService;
        _l = localizer;
    }

    /// <summary>
    /// Handles the begin passkey registration operation.
    /// </summary>
    public async Task<Result<PasskeyRegistrationOptions>> Handle(
        BeginPasskeyRegistrationCommand request,
        CancellationToken ct
    )
    {
        var adminId = _currentUser.Id;
        if (!adminId.HasValue)
        {
            _logger.LogWarning(
                "Passkey registration begin rejected: missing authenticated admin context."
            );
            return Error.Unauthorized(
                ErrorCodes.Unauthorized,
                IdentityLocalizationFallback.Get(
                    _l,
                    "auth.notAuthenticated",
                    "Authentication required"
                )
            );
        }

        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                IdentityLocalizationFallback.Get(
                    _l,
                    "passkey.impersonationForbidden",
                    "Passkey registration is forbidden while impersonating another administrator."
                )
            );
        }

        if (_sudoService is not null)
        {
            var sudoOutcome = await _sudoService.ValidateCurrentSessionElevationAsync(
                adminId.Value,
                request.StepUpToken,
                ct
            );
            if (!sudoOutcome.IsValid)
            {
                return Error.Forbidden(
                    sudoOutcome.FailureCode ?? "Identity.SudoRequired",
                    sudoOutcome.FailureMessage
                        ?? IdentityLocalizationFallback.Get(
                            _l,
                            "sudo.requiredForPasskeyRegistration",
                            "Cryptographic Sudo elevation is required before registering a passkey."
                        )
                );
            }
        }

        var admin = await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(adminId.Value, ct);
        if (admin is null)
        {
            _logger.LogWarning(
                "Passkey registration begin rejected: admin {AdminId} not found.",
                adminId.Value
            );
            return Error.NotFound(
                ErrorCodes.NotFound,
                IdentityLocalizationFallback.NotFound(_l, "admin", "Admin not found")
            );
        }

        var existingPasskeys = await _passkeyRepository.GetByAdminIdAsync(adminId.Value, ct);
        var existingCredentialIds = existingPasskeys
            .Select(p => WebAuthnChallengeHelper.FromBase64Url(p.CredentialId))
            .Where(b => b.Length > 0)
            .ToList();

        var userDisplayName = $"{admin.FirstName} {admin.LastName}".Trim();
        if (string.IsNullOrWhiteSpace(userDisplayName))
            userDisplayName = admin.Username;

        PasskeyRegistrationBeginResult beginResult;
        try
        {
            beginResult = await _webAuthnService.BeginRegistrationWithModeAsync(
                adminId.Value,
                admin.Username,
                userDisplayName,
                existingCredentialIds,
                mode: request.Mode,
                ct: ct
            );
            await _webAuthnService.ValidateCeremonyOriginForTenantAsync(
                beginResult.ResolvedOrigin,
                admin.TenantId,
                ct
            );
        }
        catch (ArgumentException ex)
        {
            return Error.Validation(ErrorCodes.ValidationFailed, ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return Error.Validation(ErrorCodes.ValidationFailed, ex.Message);
        }

        var challengeToken = await PasskeyChallengeStore.StoreAsync(
            _challengeRepository,
            _unitOfWork,
            adminId.Value,
            beginResult.Challenge,
            "registration",
            beginResult.ResolvedOrigin,
            beginResult.OptionsJson,
            beginResult.AttachmentMode,
            _distributedCache,
            _cache,
            ct,
            _webAuthnService.ChallengeTtl
        );

        _logger.LogInformation(
            "Passkey registration begun for admin {AdminId}, mode: {Mode}, device: {DeviceName}",
            adminId.Value,
            beginResult.AttachmentMode,
            request.DeviceName ?? "Unknown"
        );

        var excludeCredentials = existingPasskeys
            .Select(p => new ExcludeCredential(
                WebAuthnChallengeHelper.NormalizeChallengeVariations(p.CredentialId).b64Url,
                "public-key",
                WebAuthnChallengeHelper.ParseTransportsCsv(p.Transports)?.ToList()
            ))
            .ToList();

        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(beginResult.Challenge);
        var userIdB64Url = WebAuthnChallengeHelper.ToBase64Url(adminId.Value.ToByteArray());

        return new PasskeyRegistrationOptions(
            Challenge: challengeB64Url,
            RpId: beginResult.Options.RpId,
            RpName: beginResult.Options.RpName,
            UserId: userIdB64Url,
            UserName: admin.Username,
            UserDisplayName: userDisplayName,
            PubKeyCredParams: beginResult.Options.PubKeyCredParams,
            ExcludeCredentials: excludeCredentials.Count > 0 ? excludeCredentials : null,
            Timeout: beginResult.Options.Timeout,
            Attestation: beginResult.Options.Attestation,
            AuthenticatorSelection: beginResult.Options.AuthenticatorSelection,
            Rp: new PasskeyRpEntity(beginResult.Options.RpName, beginResult.Options.RpId),
            User: new PasskeyUserEntity(userIdB64Url, admin.Username, userDisplayName),
            ChallengeToken: challengeToken,
            Mode: beginResult.AttachmentMode
        );
    }
}
