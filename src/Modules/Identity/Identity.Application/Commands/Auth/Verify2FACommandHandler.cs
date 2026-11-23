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
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for verifying 2FA code during login (both password + 2FA and passwordless pending-ticket flows).
/// Completes the login flow for accounts with 2FA enabled, generates a lean JWT, and primes the permission cache.
/// </summary>
public sealed partial class Verify2FACommandHandler
    : IRequestHandler<Verify2FACommand, Result<Verify2FAResult>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtService _jwtService;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IAuditService _auditService;
    private readonly SecurityOptions _securityOptions;
    private readonly ILocalizer _l;
    private readonly IMapper _mapper;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ITwoFactorPendingTicketService _pendingTickets;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly IEmailSender? _emailSender;
    private readonly IDistributedLock? _distributedLock;
    private readonly IDistributedCache? _distributedCache;

    /// <summary>
    /// Initializes a new instance of the <see cref="Verify2FACommandHandler"/> class.
    /// </summary>
    public Verify2FACommandHandler(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IPasswordHasher passwordHasher,
        IJwtService jwtService,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IAuditService auditService,
        IOptions<SecurityOptions> securityOptions,
        ILocalizer localizer,
        IMapper mapper,
        IIdEncryptionService idEncryption,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ITwoFactorPendingTicketService pendingTickets,
        ISessionIssuerService? sessionIssuerService = null,
        ISecurityPolicyService? securityPolicyService = null,
        IEmailSender? emailSender = null,
        IDistributedLock? distributedLock = null,
        IDistributedCache? distributedCache = null
    )
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _passwordHasher = passwordHasher;
        _jwtService = jwtService;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _auditService = auditService;
        _securityOptions = securityOptions.Value;
        _l = localizer;
        _mapper = mapper;
        _idEncryption = idEncryption;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _pendingTickets = pendingTickets;
        _sessionIssuerService = sessionIssuerService;
        _securityPolicyService = securityPolicyService;
        _emailSender = emailSender;
        _distributedLock = distributedLock;
        _distributedCache = distributedCache;
    }

    /// <summary>
    /// Verifies the TOTP or backup code and issues JWT + refresh tokens.
    /// </summary>
    public async Task<Result<Verify2FAResult>> Handle(
        Verify2FACommand request,
        CancellationToken ct
    )
    {
        var resolved = await ResolveAdminForVerificationAsync(request, ct);
        if (resolved.Failure is not null)
            return resolved.Failure;

        var admin = resolved.Admin;
        if (admin is null)
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);

        await using var attemptLock = await TwoFactorAttemptLockHelper.AcquireAsync(
            "admin",
            admin.Id,
            _distributedLock,
            ct
        );
        var freshAdmin = await _adminRepository.GetByIdIgnoreFiltersAsync(admin.Id, ct);
        if (freshAdmin is not null && !ReferenceEquals(freshAdmin, admin))
        {
            admin.IsTwoFactorEnabled = freshAdmin.IsTwoFactorEnabled;
            admin.TwoFactorSecret = freshAdmin.TwoFactorSecret;
            admin.BackupCodesJson = freshAdmin.BackupCodesJson;
            admin.LastTwoFactorCodeUsed = freshAdmin.LastTwoFactorCodeUsed;
            admin.LastTwoFactorCodeUsedAt = freshAdmin.LastTwoFactorCodeUsedAt;
            admin.FailedLoginAttempts = freshAdmin.FailedLoginAttempts;
            admin.LockoutEnd = freshAdmin.LockoutEnd;
        }

        var eligibilityError = await ValidateAdminEligibilityAsync(admin, ct);
        if (eligibilityError is not null)
            return eligibilityError;

        if (
            !resolved.IsPendingPath
            && !_passwordHasher.Verify(request.Password!, admin.PasswordHash)
        )
        {
            await RecordFailed2FAAttemptAsync(admin, "Invalid password during 2FA", ct);
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        var codeError = await VerifyTotpOrBackupCodeAsync(
            admin,
            request.TwoFactorCode,
            resolved.IsPendingPath ? request.TwoFactorPendingToken : null,
            ct
        );
        if (codeError is not null)
            return codeError;

        // Single use: consume the ticket atomically before issuing any session; replay fails closed.
        if (
            resolved.IsPendingPath
            && await _pendingTickets.ConsumeAsync(request.TwoFactorPendingToken!, ct) is null
        )
        {
            return Error.Unauthorized(ErrorCodes.InvalidToken, _l["auth.sessionExpired"]);
        }

        var staySignedIn = resolved.IsPendingPath
            ? resolved.Ticket!.StaySignedIn
            : request.StaySignedIn;

        if (_sessionIssuerService is not null)
        {
            var session = await _sessionIssuerService.IssueAdminSessionAsync(
                new AdminSessionIssueRequest(
                    Admin: admin,
                    StaySignedIn: staySignedIn,
                    EnforceMfaChallenge: false,
                    TrustIdpMfa: true,
                    MfaSatisfied: true,
                    CheckPasswordExpiry: true,
                    EnforceConcurrentSessionLimit: true,
                    CommitUnitOfWork: true,
                    RecordLoginActivity: true
                ),
                ct
            );
            if (session.IsFailure)
                return session.Error;

            await _auditService.LogLoginAttemptAsync(admin.Username, true, true, null, ct);
            var issued = session.Value.Tokens;
            return new Verify2FAResult(
                AccessToken: issued.AccessToken,
                RefreshToken: issued.RefreshToken,
                ExpiresAt: issued.ExpiresAt,
                UserProfile: issued.UserProfile,
                MustChangePassword: issued.MustChangePassword,
                SubscriptionStatus: issued.SubscriptionStatus,
                GracePhase: issued.GracePhase,
                EditionName: issued.EditionName,
                StaySignedIn: issued.StaySignedIn,
                RequireMfaEnrollment: issued.RequireMfaEnrollment
            );
        }

        var adminWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles is null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));

        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);
        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            admin.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();
        var now = DateTime.UtcNow;

        await _refreshTokenRepository.AddAsync(
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                AdminId = admin.Id,
                Token = refreshTokenValue,
                CreatedAt = now,
                ExpiresAt = staySignedIn ? now.AddDays(7) : now.AddHours(24),
                AbsoluteExpiresAt = staySignedIn ? now.AddDays(30) : now.AddHours(24),
                StaySignedIn = staySignedIn,
            },
            ct
        );

        admin.LastLoginAt = now;
        admin.ResetFailedAttempts();
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogLoginAttemptAsync(admin.Username, true, true, null, ct);

        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(
            adminWithRoles
        );

        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;
        if (admin.TenantId.HasValue)
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                admin.TenantId.Value,
                ct
            );
            if (subInfo is not null)
            {
                subscriptionStatus = subInfo.Status;
                gracePhase = subInfo.GracePhase;
                editionName = subInfo.EditionName;
            }
        }

        var expiresAt = _jwtService.GetAccessTokenExpiresAtUtc(new DateTimeOffset(now, TimeSpan.Zero));
        if (expiresAt == default)
        {
            var minutes = _jwtService.ExpiryMinutes > 0 ? _jwtService.ExpiryMinutes : 30;
            expiresAt = now.AddMinutes(minutes);
        }

        return new Verify2FAResult(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: expiresAt,
            UserProfile: userProfile,
            MustChangePassword: admin.MustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            StaySignedIn: staySignedIn
        );
    }
}
