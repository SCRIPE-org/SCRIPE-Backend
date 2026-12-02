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
/// Begin passkey authentication — generates an assertion challenge via <c>Fido2NetLib</c>
/// and persists serialized <c>AssertionOptions</c> JSON for atomic replay-safe consumption.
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
    private readonly IDistributedCache? _distributedCache;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly ILocalizer? _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="BeginPasskeyAuthenticationHandler"/> class.
    /// </summary>
    /// <param name="adminRepository">Repository for admin lookups.</param>
    /// <param name="passkeyRepository">Repository for admin passkey lookups.</param>
    /// <param name="challengeRepository">Repository for WebAuthn challenge persistence.</param>
    /// <param name="unitOfWork">Identity unit of work.</param>
    /// <param name="webAuthnService">FIDO2/WebAuthn ceremony service.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="cache">Optional memory cache fallback for challenge storage.</param>
    /// <param name="distributedCache">Optional distributed cache for challenge storage.</param>
    /// <param name="idEncryption">Optional ID encryption service for passkey hints.</param>
    /// <param name="localizer">Optional localizer for user-facing error responses.</param>
    public BeginPasskeyAuthenticationHandler(
        IAdminRepository adminRepository,
        IAdminPasskeyRepository passkeyRepository,
        IWebAuthnChallengeRepository challengeRepository,
        IIdentityUnitOfWork unitOfWork,
        IWebAuthnService webAuthnService,
        ILogger<BeginPasskeyAuthenticationHandler> logger,
        IMemoryCache? cache = null,
        IDistributedCache? distributedCache = null,
        IIdEncryptionService? idEncryption = null,
        ILocalizer? localizer = null
    )
    {
        _adminRepository = adminRepository;
        _passkeyRepository = passkeyRepository;
        _challengeRepository = challengeRepository;
        _unitOfWork = unitOfWork;
        _webAuthnService = webAuthnService;
        _logger = logger;
        _cache = cache;
        _distributedCache = distributedCache;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    /// <summary>
    /// Handles the begin passkey authentication operation.
    /// </summary>
    /// <param name="request">Command carrying optional admin identifier and tenant hint.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Result containing serialized assertion options or a validation error if origin checks fail.</returns>
    public async Task<Result<PasskeyAuthenticationOptions>> Handle(
        BeginPasskeyAuthenticationCommand request,
        CancellationToken ct
    )
    {
        IReadOnlyList<(byte[] credentialId, string? transports)>? allowedCredentials = null;
        Guid? adminId = null;
        Guid? resolvedTenantId = null;

        if (!string.IsNullOrWhiteSpace(request.Identifier))
        {
            Guid? tenantId = null;
            if (!string.IsNullOrWhiteSpace(request.TenantId))
            {
                if (_idEncryption is null)
                {
                    return Error.Validation(
                        ErrorCodes.InvalidId,
                        IdentityLocalizationFallback.Get(
                            _l,
                            "auth.invalidTenantId",
                            "Invalid tenant ID."
                        )
                    );
                }

                tenantId = _idEncryption.TryDecrypt(request.TenantId);
                if (tenantId is null)
                {
                    return Error.Validation(
                        ErrorCodes.InvalidId,
                        IdentityLocalizationFallback.Get(
                            _l,
                            "auth.invalidTenantId",
                            "Invalid tenant ID."
                        )
                    );
                }

                if (tenantId == Guid.Empty)
                {
                    tenantId = null;
                }
            }

            if (tenantId.HasValue)
            {
                resolvedTenantId = tenantId;
                var admin = await _adminRepository.GetByIdentifierForLoginAsync(
                    request.Identifier,
                    tenantId,
                    ct
                );

                if (
                    admin is not null
                    && !admin.IsDeleted
                    && admin.IsActive
                    && admin.IsAccountActivated
                    && (
                        admin.Tenant == null
                        || (
                            admin.Tenant.IsActive
                            && !admin.Tenant.IsSuspended
                            && !admin.Tenant.IsDeleted
                        )
                    )
                )
                {
                    adminId = admin.Id;
                    var passkeys = await _passkeyRepository.GetByAdminIdAsync(admin.Id, ct);
                    if (passkeys.Count > 0)
                    {
                        allowedCredentials = passkeys
                            .Select(p =>
                                (
                                    WebAuthnChallengeHelper.FromBase64Url(p.CredentialId),
                                    p.Transports
                                )
                            )
                            .Where(x => x.Item1.Length > 0)
                            .ToList();
                    }
                }
            }
            else
            {
                var matches = await _adminRepository.FindByIdentifierAcrossTenantsAsync(
                    request.Identifier,
                    ct
                );
                var activeMatches = (matches ?? [])
                    .Where(a =>
                        !a.IsDeleted
                        && a.IsActive
                        && a.IsAccountActivated
                        && (
                            a.Tenant == null
                            || (a.Tenant.IsActive && !a.Tenant.IsSuspended && !a.Tenant.IsDeleted)
                        )
                    )
                    .ToList();

                if (activeMatches.Count == 0)
                {
                    var fallback = await _adminRepository.GetByIdentifierForLoginAsync(
                        request.Identifier,
                        null,
                        ct
                    );
                    if (
                        fallback is not null
                        && !fallback.IsDeleted
                        && fallback.IsActive
                        && fallback.IsAccountActivated
                        && (
                            fallback.Tenant == null
                            || (
                                fallback.Tenant.IsActive
                                && !fallback.Tenant.IsSuspended
                                && !fallback.Tenant.IsDeleted
                            )
                        )
                    )
                    {
                        activeMatches.Add(fallback);
                    }
                }

                if (activeMatches.Count == 1)
                {
                    adminId = activeMatches[0].Id;
                    resolvedTenantId = activeMatches[0].TenantId;
                    var passkeys = await _passkeyRepository.GetByAdminIdAsync(adminId.Value, ct);
                    if (passkeys.Count > 0)
                    {
                        allowedCredentials = passkeys
                            .Select(p =>
                                (
                                    WebAuthnChallengeHelper.FromBase64Url(p.CredentialId),
                                    p.Transports
                                )
                            )
                            .Where(x => x.Item1.Length > 0)
                            .ToList();
                    }
                }
                else if (activeMatches.Count > 1)
                {
                    // Multi-workspace ambiguity: stay discoverable (allowedCredentials = null)
                    // rather than enumerating credential IDs across workspaces to unauthenticated callers.
                    _logger.LogDebug(
                        "Multiple active workspace admins matched identifier without TenantId; issuing discoverable WebAuthn challenge."
                    );
                }
            }
        }

        PasskeyAuthenticationBeginResult beginResult;
        try
        {
            beginResult = await _webAuthnService.BeginAuthenticationWithOptionsAsync(
                allowedCredentials,
                ct: ct
            );
            if (!string.IsNullOrWhiteSpace(request.Identifier))
            {
                await _webAuthnService.ValidateCeremonyOriginForTenantAsync(
                    beginResult.ResolvedOrigin,
                    resolvedTenantId,
                    ct
                );
            }
        }
        catch (InvalidOperationException ex)
        {
            return Error.Validation(ErrorCodes.ValidationFailed, ex.Message);
        }

        var challengeToken = await PasskeyChallengeStore.StoreAsync(
            _challengeRepository,
            _unitOfWork,
            adminId,
            beginResult.Challenge,
            "authentication",
            beginResult.ResolvedOrigin,
            beginResult.OptionsJson,
            attachmentMode: null,
            _distributedCache,
            _cache,
            ct,
            _webAuthnService.ChallengeTtl
        );

        _logger.LogInformation(
            "Passkey authentication begun, discoverable: {IsDiscoverable}",
            string.IsNullOrWhiteSpace(request.Identifier)
        );

        var allowCreds = allowedCredentials
            ?.Select(ac => new AllowCredential(
                WebAuthnChallengeHelper.ToBase64Url(ac.credentialId),
                "public-key",
                WebAuthnChallengeHelper.ParseTransportsCsv(ac.transports)?.ToList()
            ))
            .ToList();

        return new PasskeyAuthenticationOptions(
            Challenge: WebAuthnChallengeHelper.ToBase64Url(beginResult.Challenge),
            RpId: beginResult.Options.RpId,
            Timeout: beginResult.Options.Timeout,
            AllowCredentials: allowCreds,
            UserVerification: beginResult.Options.UserVerification,
            ChallengeToken: challengeToken
        );
    }
}
