using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for refresh token command.
/// Generates a lean JWT and primes the server-side permission cache.
/// </summary>
public sealed partial class RefreshTokenCommandHandler
    : IRequestHandler<RefreshTokenCommand, Result<TokenResponse>>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IUserRepository _userRepository;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IJwtService _jwtService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IUserSecurityService _userSecurityService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly IAccountRevocationCache _accountRevocationCache;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ILocalizer _l;
    private readonly IMapper _mapper;
    private readonly ITenantRepository? _tenantRepository;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly IAuditService? _auditService;
    private readonly IAuditHubSubscriptionRegistry? _auditHubSubscriptions;
    private readonly ISudoService? _sudoService;
    private readonly IAuthOriginPolicyEvaluator? _authOriginPolicyEvaluator;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="RefreshTokenCommandHandler"/> class.
    /// </summary>
    public RefreshTokenCommandHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IUserRepository userRepository,
        ICustomerAccountRepository customerAccountRepository,
        IJwtService jwtService,
        IIdentityUnitOfWork unitOfWork,
        IUserSecurityService userSecurityService,
        IUserPermissionCache permissionCache,
        IAccountRevocationCache accountRevocationCache,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ILocalizer localizer,
        IMapper mapper,
        ITenantRepository? tenantRepository = null,
        ISessionIssuerService? sessionIssuerService = null,
        IAuditService? auditService = null,
        IAuditHubSubscriptionRegistry? auditHubSubscriptions = null,
        ISudoService? sudoService = null,
        IAuthOriginPolicyEvaluator? authOriginPolicyEvaluator = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _userRepository = userRepository;
        _customerAccountRepository = customerAccountRepository;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
        _userSecurityService = userSecurityService;
        _permissionCache = permissionCache;
        _accountRevocationCache = accountRevocationCache;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _l = localizer;
        _mapper = mapper;
        _tenantRepository = tenantRepository;
        _sessionIssuerService = sessionIssuerService;
        _auditService = auditService;
        _auditHubSubscriptions = auditHubSubscriptions;
        _sudoService = sudoService;
        _authOriginPolicyEvaluator = authOriginPolicyEvaluator;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Validates and rotates a refresh token, issuing a fresh JWT access token for users or customer accounts.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        RefreshTokenCommand request,
        CancellationToken ct
    )
    {
        var token = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);

        if (token == null)
            return Error.Unauthorized(ErrorCodes.SessionInvalidToken, _l["session.invalidToken"]);

        var accountId = token.UserId ?? token.CustomerAccountId;
        if (
            accountId.HasValue
            && await _accountRevocationCache.IsTokenRevokedAsync(
                accountId.Value,
                token.CreatedAt,
                ct
            )
        )
        {
            return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
        }

        if (
            token.ImpersonatorUserId.HasValue
            && await _accountRevocationCache.IsTokenRevokedAsync(
                token.ImpersonatorUserId.Value,
                token.CreatedAt,
                ct
            )
        )
        {
            return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
        }

        if (token.RevokedAt.HasValue)
        {
            // A replaced token presented again is refresh-token reuse. Revoke all account
            // sessions so the replacement chain cannot be used to establish a fresh JWT.
            if (token.ReplacedByToken != null)
                await RevokeAccountSessionsAsync(token, ct);

            return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
        }

        if (
            token.ExpiresAt < DateTime.UtcNow
            || (
                token.AbsoluteExpiresAt.HasValue && token.AbsoluteExpiresAt.Value <= DateTime.UtcNow
            )
        )
            return Error.Unauthorized(ErrorCodes.SessionExpired, _l["session.expired"]);

        if (ValidateExpectedPrincipalType(request, token) is { } portalMismatch)
            return portalMismatch;

        if (_sessionIssuerService is not null)
        {
            return await RotateViaSessionIssuerAsync(token, request, ct);
        }

        string accessToken;
        string newRefreshTokenValue = _jwtService.GenerateRefreshToken();
        var mustChangePassword = false;
        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;
        Identity.Application.DTOs.User.UserResponse? userProfile = null;

        var isImpersonatedSession = token.ImpersonatorUserId.HasValue;
        var now = DateTime.UtcNow;
        var newRefreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = token.UserId,
            CustomerAccountId = token.CustomerAccountId,
            TenantId = token.TenantId,
            // Carry impersonation flag across token rotation without extending its 8h ceiling.
            // Without this, stop-impersonation would fail after the first refresh.
            ImpersonatorUserId = token.ImpersonatorUserId,
            Token = newRefreshTokenValue,
            CreatedAt = now,
            ExpiresAt = isImpersonatedSession
                ? token.ExpiresAt
                : (token.StaySignedIn ? now.AddDays(7) : now.AddHours(24)),
            AbsoluteExpiresAt = isImpersonatedSession
                ? (token.AbsoluteExpiresAt ?? token.ExpiresAt)
                : (
                    token.AbsoluteExpiresAt
                    ?? (token.StaySignedIn ? now.AddDays(30) : now.AddHours(24))
                ),
            StaySignedIn = !isImpersonatedSession && token.StaySignedIn,
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        if (token.UserId.HasValue)
        {
            var userSession = await BuildUserRefreshSessionAsync(
                token.UserId.Value,
                token.ImpersonatorUserId,
                request.RequestOrigin,
                ct
            );
            if (userSession.IsFailure)
                return userSession.Error;

            (
                accessToken,
                mustChangePassword,
                subscriptionStatus,
                gracePhase,
                editionName,
                userProfile
            ) = userSession.Value;
        }
        else if (token.CustomerAccountId.HasValue)
        {
            var customerAccountAccessToken = await BuildCustomerAccountRefreshSessionAsync(
                token.CustomerAccountId.Value,
                request.RequestOrigin,
                ct
            );
            if (customerAccountAccessToken.IsFailure)
                return customerAccountAccessToken.Error;

            accessToken = customerAccountAccessToken.Value;
        }
        else
        {
            return Error.Unauthorized(ErrorCodes.SessionInvalidToken, _l["session.invalidToken"]);
        }

        bool rotationSucceeded;
        using (
            var rlsScope = _rlsElevation?.Begin(
                RlsElevationReason.PreAuthLookup,
                "RefreshTokenCommandHandler.RotateFallbackToken"
            )
        )
        {
            rotationSucceeded = await _unitOfWork.ExecuteInTransactionAsync(
                async transactionCt =>
                {
                    if (
                        !await _refreshTokenRepository.TryRevokeAsync(
                            token.Id,
                            "Replaced by new token",
                            newRefreshTokenValue,
                            transactionCt
                        )
                    )
                    {
                        return false;
                    }

                    await _refreshTokenRepository.AddAsync(newRefreshToken, transactionCt);
                    return true;
                },
                ct
            );
        }

        if (!rotationSucceeded)
        {
            return await ReconcileCasFailureErrorAsync(
                request.RefreshToken,
                Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]),
                ct
            );
        }

        var expiryMinutes = _jwtService.ExpiryMinutes > 0 ? _jwtService.ExpiryMinutes : 30;
        await SessionJtiBindingHelper.TryBindAsync(
            _accountRevocationCache,
            newRefreshToken.Id,
            accessToken,
            TimeSpan.FromMinutes(expiryMinutes),
            ct
        );

        var expiresAt = _jwtService.GetAccessTokenExpiresAtUtc();
        if (expiresAt == default)
        {
            var minutes = _jwtService.ExpiryMinutes > 0 ? _jwtService.ExpiryMinutes : 30;
            expiresAt = DateTime.UtcNow.AddMinutes(minutes);
        }

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: newRefreshTokenValue,
            ExpiresAt: expiresAt,
            StaySignedIn: token.StaySignedIn,
            MustChangePassword: mustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            UserProfile: userProfile
        );
    }
}
