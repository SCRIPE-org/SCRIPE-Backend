using AstraFlow.Mediator;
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
/// Begin passkey authentication — generates a challenge and returns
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
    private readonly IMemoryCache? _cache;

    /// <summary>
    /// Initializes a new instance of the <see cref="BeginPasskeyAuthenticationHandler"/> class.
    /// </summary>
    public BeginPasskeyAuthenticationHandler(
        IAdminRepository adminRepository,
        IAdminPasskeyRepository passkeyRepository,
        IWebAuthnChallengeRepository challengeRepository,
        IIdentityUnitOfWork unitOfWork,
        IWebAuthnService webAuthnService,
        ILogger<BeginPasskeyAuthenticationHandler> logger,
        IMemoryCache? cache = null
    )
    {
        _adminRepository = adminRepository;
        _passkeyRepository = passkeyRepository;
        _challengeRepository = challengeRepository;
        _unitOfWork = unitOfWork;
        _webAuthnService = webAuthnService;
        _logger = logger;
        _cache = cache;
    }

    /// <summary>
    /// Handles the begin passkey authentication operation.
    /// </summary>
    public async Task<Result<PasskeyAuthenticationOptions>> Handle(
        BeginPasskeyAuthenticationCommand request,
        CancellationToken ct
    )
    {
        IReadOnlyList<(byte[] credentialId, string? transports)>? allowedCredentials = null;
        Guid? adminId = null;

        // If an identifier is provided, resolve to a specific admin (non-discoverable flow)
        if (!string.IsNullOrWhiteSpace(request.Identifier))
        {
            Guid? tenantId = null;
            if (
                !string.IsNullOrEmpty(request.TenantId)
                && Guid.TryParse(request.TenantId, out var parsed)
            )
                tenantId = parsed;

            var admin = await _adminRepository.GetByIdentifierForLoginAsync(
                request.Identifier,
                tenantId,
                ct
            );

            if (admin is not null)
            {
                adminId = admin.Id;
                var passkeys = await _passkeyRepository.GetByAdminIdAsync(admin.Id, ct);
                if (passkeys.Count > 0)
                {
                    allowedCredentials = passkeys
                        .Select(p => (WebAuthnChallengeHelper.FromBase64Url(p.CredentialId), p.Transports))
                        .Where(x => x.Item1.Length > 0)
                        .ToList();
                }
            }
            // Don't reveal that admin wasn't found — continue with empty allow list
        }
        // If no identifier, this is a discoverable credential flow (truly passwordless)

        // Generate assertion options
        var (options, challengeBytes) = await _webAuthnService.BeginAuthenticationAsync(
            allowedCredentials
        );

        var stdBase64 = Convert.ToBase64String(challengeBytes);
        var b64Url = stdBase64.TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var challengeId = Guid.NewGuid();

        if (_cache != null)
        {
            var cached = new CachedWebAuthnChallenge(
                adminId,
                challengeBytes,
                "authentication",
                DateTime.UtcNow.AddMinutes(5),
                challengeId
            );
            _cache.Set($"passkey_challenge:{stdBase64}", cached, TimeSpan.FromMinutes(5));
            _cache.Set($"passkey_challenge:{b64Url}", cached, TimeSpan.FromMinutes(5));
            _cache.Set($"passkey_assertion_challenge:{stdBase64}", cached, TimeSpan.FromMinutes(5));
            _cache.Set($"passkey_assertion_challenge:{b64Url}", cached, TimeSpan.FromMinutes(5));
        }

        // Store challenge for verification in DB
        var challenge = new WebAuthnChallenge
        {
            Id = challengeId,
            Challenge = stdBase64,
            AdminId = adminId,
            CeremonyType = "authentication",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            IsUsed = false,
        };
        await _challengeRepository.AddAsync(challenge, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Passkey authentication begun, discoverable: {IsDiscoverable}",
            string.IsNullOrWhiteSpace(request.Identifier)
        );

        // Map to DTO
        var allowCreds = allowedCredentials
            ?.Select(ac => new AllowCredential(
                WebAuthnChallengeHelper.ToBase64Url(ac.credentialId),
                "public-key",
                ac.transports?.Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    )
                    .ToList()
            ))
            .ToList();

        return new PasskeyAuthenticationOptions(
            Challenge: b64Url,
            RpId: options.RpId,
            Timeout: options.Timeout,
            AllowCredentials: allowCreds,
            UserVerification: options.UserVerification
        );
    }
}
