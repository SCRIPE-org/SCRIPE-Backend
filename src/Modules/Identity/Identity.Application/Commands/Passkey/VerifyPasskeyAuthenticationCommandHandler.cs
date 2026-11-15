using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Verify passkey authentication — validates the assertion response,
/// performs all standard login checks, and issues JWT tokens.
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
        IMemoryCache? cache = null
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
    }

    /// <summary>
    /// Verifies a WebAuthn passkey assertion and issues a JWT session for the authenticated admin.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        VerifyPasskeyAuthenticationCommand request,
        CancellationToken ct
    )
    {
        var passkey = await _passkeyRepository.GetByCredentialIdAsync(
            request.CredentialIdBase64,
            ct
        );
        if (passkey is null)
        {
            await _auditService.LogLoginAttemptAsync(
                "passkey",
                false,
                true,
                "Unknown credential ID",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        Guid adminId;
        if (!string.IsNullOrEmpty(request.UserHandleBase64))
        {
            try
            {
                var userHandleBytes = Convert.FromBase64String(request.UserHandleBase64);
                adminId = new Guid(userHandleBytes);
            }
            catch
            {
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    _l["auth.invalidCredentials"]
                );
            }

            if (passkey.AdminId != adminId)
            {
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    _l["auth.invalidCredentials"]
                );
            }
        }
        else
        {
            adminId = passkey.AdminId;
        }


        var verificationResult = await VerifyChallengeAndAssertionAsync(
            passkey,
            adminId,
            request,
            ct
        );
        if (verificationResult.IsFailure)
            return verificationResult.Error;

        return await IssuePasskeyTokenResponseAsync(verificationResult.Value, request, ct);
    }
}
