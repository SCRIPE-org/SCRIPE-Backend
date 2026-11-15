using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Begin passkey registration — generates a challenge and returns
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
    private readonly IMemoryCache? _cache;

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
        IMemoryCache? cache = null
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
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Authentication required");

        var admin = await _adminRepository.GetByIdAsync(adminId.Value, ct);
        if (admin is null)
            return Error.NotFound(ErrorCodes.NotFound, "Admin not found");

        // Get existing passkey credential IDs for excludeCredentials
        var existingPasskeys = await _passkeyRepository.GetByAdminIdAsync(adminId.Value, ct);
        var existingCredentialIds = existingPasskeys
            .Select(p => WebAuthnChallengeHelper.FromBase64Url(p.CredentialId))
            .Where(b => b.Length > 0)
            .ToList();

        // Generate registration options via WebAuthn service
        var (options, challengeBytes) = await _webAuthnService.BeginRegistrationAsync(
            adminId.Value,
            admin.Username,
            $"{admin.FirstName} {admin.LastName}".Trim(),
            existingCredentialIds
        );

        var stdBase64 = Convert.ToBase64String(challengeBytes);
        var b64Url = stdBase64.TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var challengeId = Guid.NewGuid();

        if (_cache != null)
        {
            var cached = new CachedWebAuthnChallenge(
                adminId.Value,
                challengeBytes,
                "registration",
                DateTime.UtcNow.AddMinutes(5),
                challengeId
            );
            _cache.Set($"passkey_challenge:{stdBase64}", cached, TimeSpan.FromMinutes(5));
            _cache.Set($"passkey_challenge:{b64Url}", cached, TimeSpan.FromMinutes(5));
            _cache.Set(
                $"passkey_registration_challenge:{stdBase64}",
                cached,
                TimeSpan.FromMinutes(5)
            );
            _cache.Set($"passkey_registration_challenge:{b64Url}", cached, TimeSpan.FromMinutes(5));
        }

        // Store challenge for verification in DB
        var challenge = new WebAuthnChallenge
        {
            Id = challengeId,
            Challenge = stdBase64,
            AdminId = adminId.Value,
            CeremonyType = "registration",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            IsUsed = false,
            Origin = _currentUser.GetClaim("iss"),
        };
        await _challengeRepository.AddAsync(challenge, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Passkey registration begun for admin {AdminId}, device: {DeviceName}",
            adminId.Value,
            request.DeviceName ?? "Unknown"
        );

        // Map Fido2 options to our DTO
        var excludeCredentials = existingPasskeys
            .Select(p => new ExcludeCredential(
                WebAuthnChallengeHelper.NormalizeChallengeVariations(p.CredentialId).b64Url,
                "public-key",
                p.Transports?.Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    )
                    .ToList()
            ))
            .ToList();

        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(challengeBytes);
        var userIdB64Url = WebAuthnChallengeHelper.ToBase64Url(adminId.Value.ToByteArray());
        var userDisplayName = $"{admin.FirstName} {admin.LastName}".Trim();
        if (string.IsNullOrWhiteSpace(userDisplayName))
            userDisplayName = admin.Username;

        return new PasskeyRegistrationOptions(
            Challenge: challengeB64Url,
            RpId: options.RpId,
            RpName: options.RpName,
            UserId: userIdB64Url,
            UserName: admin.Username,
            UserDisplayName: userDisplayName,
            PubKeyCredParams: options.PubKeyCredParams,
            ExcludeCredentials: excludeCredentials.Count > 0 ? excludeCredentials : null,
            Timeout: options.Timeout,
            Attestation: options.Attestation,
            AuthenticatorSelection: options.AuthenticatorSelection,
            Rp: new PasskeyRpEntity(options.RpName, options.RpId),
            User: new PasskeyUserEntity(userIdB64Url, admin.Username, userDisplayName)
        );
    }
}
