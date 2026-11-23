using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Verify passkey authentication — consumes the challenge atomically on first attempt,
/// validates credential ownership, executes <c>Fido2NetLib</c> assertion verification,
/// performs standard account health checks, and issues JWT tokens.
/// </summary>
public sealed partial class VerifyPasskeyAuthenticationHandler
    : IRequestHandler<VerifyPasskeyAuthenticationCommand, Result<TokenResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly IWebAuthnChallengeRepository _challengeRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IWebAuthnService _webAuthnService;
    private readonly IJwtService _jwtService;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly IAuditService _auditService;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly ILogger<VerifyPasskeyAuthenticationHandler> _logger;
    private readonly IOptions<SecurityOptions> _securityOptions;
    private readonly IMemoryCache? _cache;
    private readonly IDistributedCache? _distributedCache;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly ITwoFactorPendingTicketService? _twoFactorTickets;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly ISecurityPolicyService? _securityPolicyService;

    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyPasskeyAuthenticationHandler"/> class.
    /// </summary>
    public VerifyPasskeyAuthenticationHandler(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IAdminPasskeyRepository passkeyRepository,
        IWebAuthnChallengeRepository challengeRepository,
        IIdentityUnitOfWork unitOfWork,
        IWebAuthnService webAuthnService,
        IJwtService jwtService,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        IAuditService auditService,
        IMapper mapper,
        ILocalizer l,
        ILogger<VerifyPasskeyAuthenticationHandler> logger,
        IOptions<SecurityOptions> securityOptions,
        IMemoryCache? cache = null,
        IDistributedCache? distributedCache = null,
        IIdEncryptionService? idEncryption = null,
        ITwoFactorPendingTicketService? twoFactorTickets = null,
        ISessionIssuerService? sessionIssuerService = null,
        ISecurityPolicyService? securityPolicyService = null
    )
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _passkeyRepository = passkeyRepository;
        _challengeRepository = challengeRepository;
        _unitOfWork = unitOfWork;
        _webAuthnService = webAuthnService;
        _jwtService = jwtService;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _auditService = auditService;
        _mapper = mapper;
        _l = l;
        _logger = logger;
        _securityOptions = securityOptions;
        _cache = cache;
        _distributedCache = distributedCache;
        _idEncryption = idEncryption;
        _twoFactorTickets = twoFactorTickets;
        _sessionIssuerService = sessionIssuerService;
        _securityPolicyService = securityPolicyService;
    }

    /// <summary>
    /// Verifies a WebAuthn passkey assertion and issues a JWT session for the authenticated admin.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        VerifyPasskeyAuthenticationCommand request,
        CancellationToken ct
    )
    {
        // Consume the challenge atomically FIRST to prevent concurrent replay races.
        var consumedChallenge = await PasskeyChallengeStore.ConsumeAtomicallyAsync(
            _challengeRepository,
            request.ClientDataJsonBase64,
            "authentication",
            expectedAdminId: null,
            challengeToken: request.ChallengeToken,
            _distributedCache,
            _cache,
            ct
        );

        if (consumedChallenge is null)
        {
            _logger.LogWarning(
                "Passkey authentication rejected: no valid authentication challenge found (hasChallengeToken: {HasChallengeToken}).",
                !string.IsNullOrWhiteSpace(request.ChallengeToken)
            );
            return Error.Unauthorized(
                ErrorCodes.InvalidCredentials,
                IdentityLocalizationFallback.Get(
                    _l,
                    "passkey.authChallengeInvalid",
                    "No valid authentication challenge found. Please restart login."
                )
            );
        }

        var passkey = await FindPasskeyByAnyEncodingAsync(request.CredentialIdBase64, ct);
        if (passkey is null)
        {
            _logger.LogWarning(
                "Passkey authentication rejected: unknown credential ID (length {Length}).",
                request.CredentialIdBase64.Length
            );
            await _auditService.LogLoginAttemptAsync(
                "passkey",
                false,
                true,
                "Unknown credential ID",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        byte[]? userHandleBytes = null;
        if (!string.IsNullOrWhiteSpace(request.UserHandleBase64))
        {
            userHandleBytes = WebAuthnChallengeHelper.FromBase64Url(request.UserHandleBase64);
            if (userHandleBytes.Length != 16)
            {
                _logger.LogWarning(
                    "Passkey authentication rejected for passkey {PasskeyId} (admin {AdminId}): unexpected userHandle byte length {Length}.",
                    passkey.Id,
                    passkey.AdminId,
                    userHandleBytes.Length
                );
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    _l["auth.invalidCredentials"]
                );
            }

            var claimedAdminId = new Guid(userHandleBytes);
            if (passkey.AdminId != claimedAdminId)
            {
                _logger.LogWarning(
                    "Passkey authentication rejected for passkey {PasskeyId}: claimed userHandle admin {ClaimedAdminId} does not match passkey owner {OwnerAdminId}.",
                    passkey.Id,
                    claimedAdminId,
                    passkey.AdminId
                );
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    _l["auth.invalidCredentials"]
                );
            }
        }

        if (
            consumedChallenge.AdminId.HasValue
            && consumedChallenge.AdminId.Value != passkey.AdminId
        )
        {
            _logger.LogWarning(
                "Passkey authentication rejected for passkey {PasskeyId}: challenge bound to admin {ChallengeAdminId} does not match passkey owner {OwnerAdminId}.",
                passkey.Id,
                consumedChallenge.AdminId.Value,
                passkey.AdminId
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        var verificationResult = await VerifyAssertionAndAccountHealthAsync(
            passkey,
            consumedChallenge,
            userHandleBytes,
            request,
            ct
        );
        if (verificationResult.IsFailure)
            return verificationResult.Error;

        var (verifiedAdmin, adminWithRoles, mfaSatisfied) = verificationResult.Value;
        return await IssuePasskeyTokenResponseAsync(
            verifiedAdmin,
            mfaSatisfied,
            request,
            ct,
            adminWithRoles
        );
    }

    private async Task<AdminPasskey?> FindPasskeyByAnyEncodingAsync(
        string credentialIdInput,
        CancellationToken ct
    )
    {
        var rawBytes = WebAuthnChallengeHelper.FromBase64Url(credentialIdInput);
        if (rawBytes.Length > 0)
        {
            var b64Url = WebAuthnChallengeHelper.ToBase64Url(rawBytes);
            var std = Convert.ToBase64String(rawBytes);
            var byB64Url = await _passkeyRepository.GetByCredentialIdAsync(b64Url, ct);
            if (byB64Url is not null)
                return byB64Url;

            if (!string.Equals(b64Url, std, StringComparison.Ordinal))
            {
                var byStd = await _passkeyRepository.GetByCredentialIdAsync(std, ct);
                if (byStd is not null)
                    return byStd;
            }
        }

        return await _passkeyRepository.GetByCredentialIdAsync(credentialIdInput.Trim(), ct);
    }
}
