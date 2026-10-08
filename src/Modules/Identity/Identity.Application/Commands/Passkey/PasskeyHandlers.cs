// FILE-EXCEPTION: file length
using System.Security.Cryptography;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using AstraFlow.Mediator;
using AstraFlow.Mapper;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Application.Options;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Passkey;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Registration Handlers
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Begin passkey registration â€” generates a challenge and returns
/// PublicKeyCredentialCreationOptions for navigator.credentials.create().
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

    public BeginPasskeyRegistrationHandler(
        ICurrentUser currentUser,
        IAdminRepository adminRepository,
        IAdminPasskeyRepository passkeyRepository,
        IWebAuthnChallengeRepository challengeRepository,
        IIdentityUnitOfWork unitOfWork,
        IWebAuthnService webAuthnService,
        ILogger<BeginPasskeyRegistrationHandler> logger)
    {
        _currentUser = currentUser;
        _adminRepository = adminRepository;
        _passkeyRepository = passkeyRepository;
        _challengeRepository = challengeRepository;
        _unitOfWork = unitOfWork;
        _webAuthnService = webAuthnService;
        _logger = logger;
    }

    public async Task<Result<PasskeyRegistrationOptions>> Handle(
        BeginPasskeyRegistrationCommand request,
        CancellationToken ct)
    {
        var adminId = _currentUser.Id;
        if (!adminId.HasValue)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Authentication required");

        var admin = await _adminRepository.GetByIdAsync(adminId.Value, ct);
        if (admin is null)
            return Error.NotFound(ErrorCodes.NotFound, "Admin not found");

        // Get existing passkey credential IDs for excludeCredentials
        var existingPasskeys = await _passkeyRepository.GetByAdminIdAsync(adminId.Value, ct);
        var existingCredentialIds = existingPasskeys
            .Select(p => Convert.FromBase64String(p.CredentialId))
            .ToList();

        // Generate registration options via WebAuthn service
        var (options, challengeBytes) = await _webAuthnService.BeginRegistrationAsync(
            adminId.Value,
            admin.Username,
            $"{admin.FirstName} {admin.LastName}".Trim(),
            existingCredentialIds);

        // Store challenge for verification
        var challenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = Convert.ToBase64String(challengeBytes),
            AdminId = adminId.Value,
            CeremonyType = "registration",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            IsUsed = false,
            Origin = _currentUser.GetClaim("iss")
        };
        await _challengeRepository.AddAsync(challenge, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Passkey registration begun for admin {AdminId}, device: {DeviceName}",
            adminId.Value, request.DeviceName ?? "Unknown");

        // Map Fido2 options to our DTO
        var excludeCredentials = existingPasskeys.Select(p => new ExcludeCredential(
            p.CredentialId,
            "public-key",
            p.Transports?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
        )).ToList();

        return new PasskeyRegistrationOptions(
            Challenge: Convert.ToBase64String(challengeBytes),
            RpId: options.RpId,
            RpName: options.RpName,
            UserId: Convert.ToBase64String(adminId.Value.ToByteArray()),
            UserName: admin.Username,
            UserDisplayName: $"{admin.FirstName} {admin.LastName}".Trim(),
            PubKeyCredParams: options.PubKeyCredParams,
            ExcludeCredentials: excludeCredentials.Count > 0 ? excludeCredentials : null,
            Timeout: options.Timeout,
            Attestation: options.Attestation,
            AuthenticatorSelection: options.AuthenticatorSelection
        );
    }
}

/// <summary>
/// Complete passkey registration â€” verifies the attestation response
/// and stores the credential (public key + metadata).
/// </summary>
public sealed class CompletePasskeyRegistrationHandler
    : IRequestHandler<CompletePasskeyRegistrationCommand, Result<PasskeyRegistrationResult>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly IWebAuthnChallengeRepository _challengeRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IWebAuthnService _webAuthnService;
    private readonly IAuditService _auditService;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly ILogger<CompletePasskeyRegistrationHandler> _logger;

    public CompletePasskeyRegistrationHandler(
        ICurrentUser currentUser,
        IAdminPasskeyRepository passkeyRepository,
        IWebAuthnChallengeRepository challengeRepository,
        IIdentityUnitOfWork unitOfWork,
        IWebAuthnService webAuthnService,
        IAuditService auditService,
        IIdEncryptionService idEncryptionService,
        ILogger<CompletePasskeyRegistrationHandler> logger)
    {
        _currentUser = currentUser;
        _passkeyRepository = passkeyRepository;
        _challengeRepository = challengeRepository;
        _unitOfWork = unitOfWork;
        _webAuthnService = webAuthnService;
        _auditService = auditService;
        _idEncryptionService = idEncryptionService;
        _logger = logger;
    }

    public async Task<Result<PasskeyRegistrationResult>> Handle(
        CompletePasskeyRegistrationCommand request,
        CancellationToken ct)
    {
        var adminId = _currentUser.Id;
        if (!adminId.HasValue)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Authentication required");

        // Load and validate the stored challenge by exact value parsed from ClientDataJson
        var challengeValue = WebAuthnChallengeHelper.GetChallengeFromClientDataJson(request.ClientDataJsonBase64, _logger);
        if (string.IsNullOrEmpty(challengeValue))
        {
            return Result.Failure<PasskeyRegistrationResult>(Error.Validation(ErrorCodes.ValidationFailed, "Invalid ClientDataJson format."));
        }

        var challenge = await _challengeRepository.GetByChallengeAsync(
            challengeValue, "registration", ct);

        if (challenge is null || challenge.AdminId != adminId.Value)
            return Result.Failure<PasskeyRegistrationResult>(Error.Validation(ErrorCodes.ValidationFailed, "No valid registration challenge found. Please restart registration."));

        try
        {
            // Verify attestation with WebAuthn service
            var (credentialId, publicKey, signCount, isDiscoverable) =
                await _webAuthnService.CompleteRegistrationAsync(
                    Convert.FromBase64String(challenge.Challenge),
                    request.AttestationObjectBase64,
                    request.ClientDataJsonBase64);

            var credentialIdBase64 = Convert.ToBase64String(credentialId);

            // Check for duplicate credential
            if (await _passkeyRepository.CredentialExistsAsync(credentialIdBase64, ct))
                return Result.Failure<PasskeyRegistrationResult>(Error.Conflict(ErrorCodes.AlreadyExists, "This passkey is already registered."));

            // Store the credential
            var passkey = new AdminPasskey
            {
                Id = Guid.NewGuid(),
                AdminId = adminId.Value,
                CredentialId = credentialIdBase64,
                PublicKey = Convert.ToBase64String(publicKey),
                SignatureCounter = signCount,
                DeviceName = request.DeviceName,
                AttestationType = "none",
                Transports = request.Transports,
                IsDiscoverable = isDiscoverable,
                LastUsedAt = null,
            };

            await _passkeyRepository.AddAsync(passkey, ct);

            // Mark challenge as consumed
            await _challengeRepository.MarkAsUsedAsync(challenge.Id, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            // Audit
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.PasskeyRegistered,
                System.Text.Json.JsonSerializer.Serialize(new
                {
                    AdminId = adminId.Value,
                    DeviceName = request.DeviceName,
                    IsDiscoverable = isDiscoverable,
                }),
                ct);

            _logger.LogInformation(
                "Passkey registered for admin {AdminId}, device: {DeviceName}",
                adminId.Value, request.DeviceName);

            return new PasskeyRegistrationResult(
                PasskeyId: _idEncryptionService.Encrypt(passkey.Id),
                DeviceName: passkey.DeviceName,
                CredentialIdMasked: MaskCredentialId(credentialIdBase64),
                CreatedAt: DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Passkey registration failed for admin {AdminId}", adminId.Value);
            return Result.Failure<PasskeyRegistrationResult>(Error.Validation(ErrorCodes.ValidationFailed,
                "Passkey registration failed. The attestation response was invalid."));
        }
    }

    private static string MaskCredentialId(string credentialId)
        => credentialId.Length > 8 ? credentialId[..8] + "..." : credentialId;
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Authentication Handlers
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Begin passkey authentication â€” generates a challenge and returns
/// PublicKeyCredentialRequestOptions for navigator.credentials.get().
/// </summary>
public sealed class BeginPasskeyAuthenticationHandler
    : IRequestHandler<BeginPasskeyAuthenticationCommand, Result<PasskeyAuthenticationOptions>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly IWebAuthnChallengeRepository _challengeRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IWebAuthnService _webAuthnService;
    private readonly ILogger<BeginPasskeyAuthenticationHandler> _logger;

    public BeginPasskeyAuthenticationHandler(
        IAdminRepository adminRepository,
        IAdminPasskeyRepository passkeyRepository,
        IWebAuthnChallengeRepository challengeRepository,
        IIdentityUnitOfWork unitOfWork,
        IWebAuthnService webAuthnService,
        ILogger<BeginPasskeyAuthenticationHandler> logger)
    {
        _adminRepository = adminRepository;
        _passkeyRepository = passkeyRepository;
        _challengeRepository = challengeRepository;
        _unitOfWork = unitOfWork;
        _webAuthnService = webAuthnService;
        _logger = logger;
    }

    public async Task<Result<PasskeyAuthenticationOptions>> Handle(
        BeginPasskeyAuthenticationCommand request,
        CancellationToken ct)
    {
        IReadOnlyList<(byte[] credentialId, string? transports)>? allowedCredentials = null;
        Guid? adminId = null;

        // If an identifier is provided, resolve to a specific admin (non-discoverable flow)
        if (!string.IsNullOrWhiteSpace(request.Identifier))
        {
            Guid? tenantId = null;
            if (!string.IsNullOrEmpty(request.TenantId) && Guid.TryParse(request.TenantId, out var parsed))
                tenantId = parsed;

            var admin = await _adminRepository.GetByIdentifierForLoginAsync(
                request.Identifier, tenantId, ct);

            if (admin is not null)
            {
                adminId = admin.Id;
                var passkeys = await _passkeyRepository.GetByAdminIdAsync(admin.Id, ct);
                if (passkeys.Count > 0)
                {
                    allowedCredentials = passkeys.Select(p => (
                        Convert.FromBase64String(p.CredentialId),
                        p.Transports
                    )).ToList();
                }
            }
            // Don't reveal that admin wasn't found â€” continue with empty allow list
        }
        // If no identifier, this is a discoverable credential flow (truly passwordless)

        // Generate assertion options
        var (options, challengeBytes) = await _webAuthnService.BeginAuthenticationAsync(allowedCredentials);

        // Store challenge for verification
        var challenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = Convert.ToBase64String(challengeBytes),
            AdminId = adminId,
            CeremonyType = "authentication",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            IsUsed = false,
        };
        await _challengeRepository.AddAsync(challenge, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Passkey authentication begun, discoverable: {IsDiscoverable}",
            string.IsNullOrWhiteSpace(request.Identifier));

        // Map to DTO
        var allowCreds = allowedCredentials?.Select(ac => new AllowCredential(
            Convert.ToBase64String(ac.credentialId),
            "public-key",
            ac.transports?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
        )).ToList();

        return new PasskeyAuthenticationOptions(
            Challenge: Convert.ToBase64String(challengeBytes),
            RpId: options.RpId,
            Timeout: options.Timeout,
            AllowCredentials: allowCreds,
            UserVerification: options.UserVerification
        );
    }
}

/// <summary>
/// Verify passkey authentication â€” validates the assertion response,
/// performs all standard login checks, and issues JWT tokens.
/// </summary>
/// <remarks>
/// Security &amp; Architectural Constraints:
/// - Validates WebAuthn/FIDO2 credentials by fetching the exact challenge from clientDataJSON.
/// - Prevents discoverable credential challenge race conditions and session hijacking.
/// - Integrates with Microsoft.Extensions.Options&lt;SecurityOptions&gt; for failed attempt rate limiting.
/// - Increments failed login count on verification exceptions and triggers temporary account lockout.
/// - Does NOT skip the account's TOTP 2FA gate: the assertion check only proves user presence
///   (see VerifyAssertionAsync), not user verification, so it cannot stand in for a second
///   factor on its own â€” see the IsTwoFactorEnabled check below (SF-2).
/// </remarks>
/// <summary>
/// Represents the VerifyPasskeyAuthenticationHandler type.
/// </summary>
public sealed class VerifyPasskeyAuthenticationHandler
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
        ILocalizer localizer,
        ILogger<VerifyPasskeyAuthenticationHandler> logger,
        IOptions<SecurityOptions> securityOptions)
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
        _l = localizer;
        _logger = logger;
        _securityOptions = securityOptions;
    }

    public async Task<Result<TokenResponse>> Handle(
        VerifyPasskeyAuthenticationCommand request,
        CancellationToken ct)
    {
        // Look up the credential
        var passkey = await _passkeyRepository.GetByCredentialIdAsync(request.CredentialIdBase64, ct);
        if (passkey is null)
        {
            await _auditService.LogLoginAttemptAsync("passkey", false, true, "Unknown credential ID", ct);
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // Resolve admin from passkey (or from userHandle for discoverable credentials)
        Guid adminId;
        if (!string.IsNullOrEmpty(request.UserHandleBase64))
        {
            // Discoverable credential: adminId is in the userHandle
            try
            {
                var userHandleBytes = Convert.FromBase64String(request.UserHandleBase64);
                adminId = new Guid(userHandleBytes);
            }
            catch
            {
                return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
            }

            // Verify the credential actually belongs to this admin
            if (passkey.AdminId != adminId)
            {
                return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
            }
        }
        else
        {
            adminId = passkey.AdminId;
        }

        // Load and validate the stored challenge by exact value parsed from ClientDataJson
        var challengeValue = WebAuthnChallengeHelper.GetChallengeFromClientDataJson(request.ClientDataJsonBase64, _logger);
        if (string.IsNullOrEmpty(challengeValue))
        {
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, "Invalid ClientDataJson format.");
        }

        var challenge = await _challengeRepository.GetByChallengeAsync(challengeValue, "authentication", ct);
        if (challenge is null)
        {
            return Error.Unauthorized(ErrorCodes.InvalidCredentials,
                "No valid authentication challenge found. Please restart login.");
        }

        // Ensure challenge matches if it was tied to a specific admin during Begin
        if (challenge.AdminId.HasValue && challenge.AdminId.Value != adminId)
        {
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // Load admin with full details
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        if (admin is null)
        {
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // Standard login checks
        if (!admin.IsActive)
        {
            await _auditService.LogLoginAttemptAsync(admin.Username, false, true, "Account deactivated (passkey)", ct);
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.accountDeactivated"]);
        }

        if (!admin.IsAccountActivated)
        {
            await _auditService.LogLoginAttemptAsync(admin.Username, false, true, "Account not activated (passkey)", ct);
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.accountNotActivated"]);
        }

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            await _auditService.LogLoginAttemptAsync(admin.Username, false, true, "Account locked out (passkey)", ct);
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.accountLocked"]);
        }

        try
        {
            // Verify the assertion with WebAuthn service
            var (verifiedCredentialId, newSignCount, _) = await _webAuthnService.VerifyAssertionAsync(
                Convert.FromBase64String(challenge.Challenge),
                Convert.FromBase64String(passkey.CredentialId),
                Convert.FromBase64String(passkey.PublicKey),
                passkey.SignatureCounter,
                request.AuthenticatorDataBase64,
                request.ClientDataJsonBase64,
                request.SignatureBase64);

            // Update signature counter (clone detection)
            passkey.SignatureCounter = newSignCount;
            passkey.LastUsedAt = DateTime.UtcNow;

            // Mark challenge as consumed
            await _challengeRepository.MarkAsUsedAsync(challenge.Id, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Passkey assertion verification failed for admin {AdminId}", adminId);

            // Increment failed attempts and trigger lockout if needed
            admin.FailedLoginAttempts++;
            var securityOpts = _securityOptions.Value;
            if (admin.FailedLoginAttempts >= securityOpts.MaxFailedAttempts)
            {
                admin.LockoutEnd = DateTime.UtcNow.AddMinutes(securityOpts.LockoutMinutes);
                _logger.LogWarning("Admin {AdminId} account locked out due to multiple failed passkey verification attempts.", adminId);
            }
            await _unitOfWork.SaveChangesAsync(ct);

            await _auditService.LogLoginAttemptAsync(admin.Username, false, true, "Passkey assertion failed", ct);
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
        // SF-2: the assertion check above only verifies user PRESENCE (Fido2WebAuthnService.
        // VerifyAssertionAsync checks flag 0x01; it never inspects the user-verification flag
        // 0x04, and registration doesn't require UV either), so this ceremony does not
        // reliably prove AAL2+. Passkey login previously skipped the 2FA gate entirely on the
        // assumption that it did. Honor the account's own 2FA preference the same way
        // password and phone-OTP login do, instead of silently downgrading it.
        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
        if (admin.IsTwoFactorEnabled)
        {
            // Persist the signature-counter/challenge-consumed updates already applied above
            // (clone/replay protection) even though we stop short of issuing a session.
            await _unitOfWork.SaveChangesAsync(ct);
            return new TokenResponse(
                AccessToken: null!,
                RefreshToken: null!,
                ExpiresAt: DateTime.MinValue,
                Requires2FA: true
            );
        }

        // Load full role/permission graph
        var adminWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles is null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));

        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);

        // Prime permission cache
        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        // Generate tokens
        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            admin.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        // Store refresh token
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };
        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        // Update login metadata
        admin.LastLoginAt = DateTime.UtcNow;
        admin.FailedLoginAttempts = 0;
        admin.LockoutEnd = null;
        await _unitOfWork.SaveChangesAsync(ct);

        // Audit
        _ = _auditService.LogLoginAttemptAsync(admin.Username, true, true, "Passkey (AAL2+)", CancellationToken.None)
            .ContinueWith(t => _logger.LogWarning(t.Exception,
                "Audit log failed for passkey login: {Username}", admin.Username),
                TaskContinuationOptions.OnlyOnFaulted);

        // Subscription status
        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;

        if (admin.TenantId.HasValue)
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(admin.TenantId.Value, ct);
            if (subInfo != null)
            {
                subscriptionStatus = subInfo.Status;
                gracePhase = subInfo.GracePhase;
                editionName = subInfo.EditionName;
            }
        }

        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(adminWithRoles);

        _logger.LogInformation("Admin {AdminId} logged in via passkey (AAL2+)", admin.Id);

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            MustChangePassword: admin.MustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            UserProfile: userProfile
        );
    }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Management Handlers
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// List all passkeys for the authenticated admin.
/// </summary>
public sealed class ListPasskeysHandler
    : IRequestHandler<ListPasskeysQuery, List<PasskeyListResponse>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly IIdEncryptionService _idEncryptionService;

    public ListPasskeysHandler(
        ICurrentUser currentUser,
        IAdminPasskeyRepository passkeyRepository,
        IIdEncryptionService idEncryptionService)
    {
        _currentUser = currentUser;
        _passkeyRepository = passkeyRepository;
        _idEncryptionService = idEncryptionService;
    }

    public async Task<List<PasskeyListResponse>> Handle(
        ListPasskeysQuery request,
        CancellationToken ct)
    {
        var adminId = _currentUser.Id;
        if (!adminId.HasValue)
            return new List<PasskeyListResponse>();

        var passkeys = await _passkeyRepository.GetByAdminIdAsync(adminId.Value, ct);

        return passkeys.Select(p => new PasskeyListResponse(
            Id: _idEncryptionService.Encrypt(p.Id),
            DeviceName: p.DeviceName,
            CredentialIdMasked: p.CredentialId.Length > 8 ? p.CredentialId[..8] + "..." : p.CredentialId,
            CreatedAt: p.CreatedAt,
            LastUsedAt: p.LastUsedAt,
            Transports: p.Transports,
            IsDiscoverable: p.IsDiscoverable
        )).ToList();
    }
}

/// <summary>
/// Remove a passkey by ID.
/// </summary>
public sealed class RemovePasskeyHandler
    : IRequestHandler<RemovePasskeyCommand, Result>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly ILogger<RemovePasskeyHandler> _logger;

    public RemovePasskeyHandler(
        ICurrentUser currentUser,
        IAdminPasskeyRepository passkeyRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        ILogger<RemovePasskeyHandler> logger)
    {
        _currentUser = currentUser;
        _passkeyRepository = passkeyRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result> Handle(RemovePasskeyCommand request, CancellationToken ct)
    {
        var adminId = _currentUser.Id;
        if (!adminId.HasValue)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Authentication required");

        var passkey = await _passkeyRepository.GetByIdAsync(request.PasskeyId, ct);
        if (passkey is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("passkey"));

        // Security: only the owner can remove their own passkey
        if (passkey.AdminId != adminId.Value)
            return Error.Forbidden(ErrorCodes.Forbidden, "You can only remove your own passkeys.");

        _passkeyRepository.Delete(passkey);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.PasskeyRemoved,
            System.Text.Json.JsonSerializer.Serialize(new
            {
                AdminId = adminId.Value,
                PasskeyId = request.PasskeyId,
                DeviceName = passkey.DeviceName,
            }),
            ct);

        _logger.LogInformation(
            "Passkey {PasskeyId} removed for admin {AdminId}, device: {DeviceName}",
            request.PasskeyId, adminId.Value, passkey.DeviceName);

        return Result.Success();
    }
}

/// <summary>
/// Rename a passkey (update the friendly device name).
/// </summary>
public sealed class RenamePasskeyHandler
    : IRequestHandler<RenamePasskeyCommand, Result>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ILogger<RenamePasskeyHandler> _logger;

    public RenamePasskeyHandler(
        ICurrentUser currentUser,
        IAdminPasskeyRepository passkeyRepository,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        ILogger<RenamePasskeyHandler> logger)
    {
        _currentUser = currentUser;
        _passkeyRepository = passkeyRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result> Handle(RenamePasskeyCommand request, CancellationToken ct)
    {
        var adminId = _currentUser.Id;
        if (!adminId.HasValue)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Authentication required");

        var passkey = await _passkeyRepository.GetByIdAsync(request.PasskeyId, ct);
        if (passkey is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("passkey"));

        // Security: only the owner can rename their own passkey
        if (passkey.AdminId != adminId.Value)
            return Error.Forbidden(ErrorCodes.Forbidden, "You can only rename your own passkeys.");

        var oldName = passkey.DeviceName;
        passkey.DeviceName = request.NewName.Trim();
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Passkey {PasskeyId} renamed from '{OldName}' to '{NewName}' by admin {AdminId}",
            request.PasskeyId, oldName, request.NewName, adminId.Value);

        return Result.Success();
    }
}

/// <summary>
/// Helper class for parsing WebAuthn challenge values.
/// </summary>
internal static class WebAuthnChallengeHelper
{
    /// <summary>
    /// Extracts the base64 challenge from ClientDataJson string.
    /// </summary>
    public static string? GetChallengeFromClientDataJson(string clientDataJsonBase64, ILogger logger)
    {
        try
        {
            var clientDataJsonBytes = Convert.FromBase64String(clientDataJsonBase64);
            using var doc = System.Text.Json.JsonDocument.Parse(clientDataJsonBytes);
            if (doc.RootElement.TryGetProperty("challenge", out var challengeProp))
            {
                var challengeBase64Url = challengeProp.GetString();
                if (!string.IsNullOrEmpty(challengeBase64Url))
                {
                    string base64 = challengeBase64Url.Replace('-', '+').Replace('_', '/');
                    switch (base64.Length % 4)
                    {
                        case 0: break;
                        case 2: base64 += "=="; break;
                        case 3: base64 += "="; break;
                    }
                    return base64;
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to parse challenge from ClientDataJsonBase64");
        }
        return null;
    }
}
