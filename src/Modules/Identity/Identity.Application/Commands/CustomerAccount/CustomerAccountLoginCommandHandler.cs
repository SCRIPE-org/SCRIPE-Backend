using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Executes the business operations for processing the <see cref="CustomerAccountLoginCommand"/> command.
/// Enforces tenant suspension/lockout policy, user-bound 2FA pending tickets, password expiry,
/// and authoritative session issuance.
/// </summary>
public sealed partial class CustomerAccountLoginCommandHandler
    : IRequestHandler<CustomerAccountLoginCommand, Result<TokenResponse>>
{
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtService _jwtService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly SecurityOptions _securityOptions;
    private readonly ILocalizer _l;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly ITwoFactorPendingTicketService? _twoFactorTickets;
    private readonly IAuditService? _auditService;
    private readonly ITenantPasswordValidator? _tenantPasswordValidator;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IAuthOriginPolicyEvaluator? _authOriginPolicyEvaluator;

    /// <summary>
    /// Initializes a new instance of the <see cref="CustomerAccountLoginCommandHandler"/> class.
    /// </summary>
    public CustomerAccountLoginCommandHandler(
        ICustomerAccountRepository customerAccountRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IPasswordHasher passwordHasher,
        IJwtService jwtService,
        IIdentityUnitOfWork unitOfWork,
        IOptions<SecurityOptions> securityOptions,
        ILocalizer localizer,
        ISessionIssuerService? sessionIssuerService = null,
        ISecurityPolicyService? securityPolicyService = null,
        ITwoFactorPendingTicketService? twoFactorTickets = null,
        IAuditService? auditService = null,
        ITenantPasswordValidator? tenantPasswordValidator = null,
        ITenantRepository? tenantRepository = null,
        IAuthOriginPolicyEvaluator? authOriginPolicyEvaluator = null
    )
    {
        _customerAccountRepository = customerAccountRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _passwordHasher = passwordHasher;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
        _securityOptions = securityOptions.Value;
        _l = localizer;
        _sessionIssuerService = sessionIssuerService;
        _securityPolicyService = securityPolicyService;
        _twoFactorTickets = twoFactorTickets;
        _auditService = auditService;
        _tenantPasswordValidator = tenantPasswordValidator;
        _tenantRepository = tenantRepository;
        _authOriginPolicyEvaluator = authOriginPolicyEvaluator;
    }

    /// <summary>
    /// Handles the user login operation.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        CustomerAccountLoginCommand request,
        CancellationToken ct
    )
    {
        var user = await _customerAccountRepository.GetByUsernameOrEmailAsync(request.Username, ct);
        if (user == null)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await LogAttemptAsync(request.Username, false, "User not found", ct);
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        if (await ValidateOriginOrRejectAsync(request, user, ct) is { } originError)
            return originError;

        // Check if locked out
        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await LogAttemptAsync(
                request.Username,
                false,
                $"Account locked until {user.LockoutEnd:g}",
                ct
            );
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
            );
        }

        // Check tenant deactivation, soft-delete, and suspension FIRST (before IsActive)
        if (user.Tenant != null && (!user.Tenant.IsActive || user.Tenant.IsDeleted))
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await LogAttemptAsync(request.Username, false, "Tenant deactivated", ct);
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        }

        // Suspension deactivates users, so show the real reason
        if (user.Tenant != null && user.Tenant.IsSuspended)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            var isCanceled = user.Tenant.SuspensionType == "Canceled";
            var reason = user.Tenant.SuspensionReason;
            var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
            var message = string.IsNullOrEmpty(reason) ? _l[locKey] : $"{_l[locKey]} — {reason}";

            await LogAttemptAsync(
                request.Username,
                false,
                $"Tenant is {user.Tenant.SuspensionType}",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, message);
        }

        if (!user.IsActive || !user.IsAccountActivated)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await LogAttemptAsync(
                request.Username,
                false,
                user.IsActive ? "Account not activated" : "Account deactivated",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (
            await TenantSsoPolicyHelper.IsSsoOnlyTenantAsync(
                user.Tenant,
                user.TenantId,
                _securityPolicyService,
                _tenantRepository,
                ct
            )
        )
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await LogAttemptAsync(
                request.Username,
                false,
                "Local password login rejected: tenant enforces SsoOnly",
                ct
            );
            return Error.Forbidden(
                TenantSsoPolicyHelper.SsoRequiredErrorCode,
                "Single Sign-On (SSO) is required for this workspace. Local password login is disabled."
            );
        }

        // Verify password
        if (!user.VerifyPassword(request.Password, _passwordHasher.Verify))
        {
            var maxAttempts = Math.Max(1, _securityOptions.MaxFailedAttempts);
            var lockoutMinutes = Math.Max(1, _securityOptions.LockoutMinutes);
            if (_securityPolicyService is not null)
            {
                var policy = await _securityPolicyService.GetEffectivePolicyAsync(
                    user.TenantId != Guid.Empty ? user.TenantId : null,
                    ct
                );
                if (policy.Lockout.MaxAttempts > 0)
                    maxAttempts = policy.Lockout.MaxAttempts;
                if (policy.Lockout.LockoutMinutes > 0)
                    lockoutMinutes = policy.Lockout.LockoutMinutes;
            }

            user.RecordFailedAttempt(maxAttempts, lockoutMinutes);
            await _unitOfWork.SaveChangesAsync(ct);

            var locked = user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow;
            await LogAttemptAsync(
                request.Username,
                false,
                locked ? "Account locked" : "Invalid password",
                ct
            );

            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        if (_sessionIssuerService is not null)
        {
            var session = await _sessionIssuerService.IssueCustomerAccountSessionAsync(
                new CustomerAccountSessionIssueRequest(
                    CustomerAccount: user,
                    StaySignedIn: request.StaySignedIn,
                    DeviceInfo: request.DeviceInfo,
                    IpAddress: request.IpAddress,
                    EnforceMfaChallenge: true,
                    TwoFactorSource: "user:login",
                    CheckPasswordExpiry: true,
                    EnforceConcurrentSessionLimit: true,
                    CommitUnitOfWork: true,
                    RecordLoginActivity: true
                ),
                ct
            );
            if (session.IsFailure)
                return session.Error;

            if (!session.Value.UsedPendingTicketChallenge)
            {
                await LogAttemptAsync(request.Username, true, null, ct);
            }

            return session.Value.Tokens;
        }

        // 2FA Challenge
        if (user.IsTwoFactorEnabled)
        {
            var pendingToken = _twoFactorTickets is not null
                ? await _twoFactorTickets.IssueForCustomerAccountAsync(
                    user.Id,
                    "user:login",
                    request.StaySignedIn,
                    ct
                )
                : null;
            return new TokenResponse(
                AccessToken: string.Empty,
                RefreshToken: string.Empty,
                ExpiresAt: DateTime.MinValue,
                Requires2FA: true,
                StaySignedIn: request.StaySignedIn,
                TwoFactorPendingToken: pendingToken
            );
        }

        await ApplyPasswordExpiryIfNeededAsync(user, ct);

        var now = DateTime.UtcNow;
        var accessToken = _jwtService.GenerateCustomerAccountToken(
            user.Id,
            user.Username,
            user.TenantId,
            mustChangePassword: user.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            CustomerAccountId = user.Id,
            TenantId = user.TenantId,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = request.StaySignedIn ? now.AddDays(7) : now.AddHours(24),
            AbsoluteExpiresAt = request.StaySignedIn ? now.AddDays(30) : now.AddHours(24),
            StaySignedIn = request.StaySignedIn,
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        // Reset failed attempts on successful login
        user.LastLoginAt = now;
        user.ResetFailedAttempts();
        await _unitOfWork.SaveChangesAsync(ct);
        await LogAttemptAsync(request.Username, true, null, ct);

        var expiresAt = _jwtService.GetAccessTokenExpiresAtUtc(
            new DateTimeOffset(now, TimeSpan.Zero)
        );
        if (expiresAt == default)
        {
            var minutes = _jwtService.ExpiryMinutes > 0 ? _jwtService.ExpiryMinutes : 30;
            expiresAt = now.AddMinutes(minutes);
        }

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: expiresAt,
            StaySignedIn: request.StaySignedIn,
            MustChangePassword: user.MustChangePassword
        );
    }
}
