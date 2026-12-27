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
/// Enforces tenant suspension/lockout policy, account-bound 2FA pending tickets, password expiry,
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

    /// <summary>Configures customer authentication, policy checks and session issuance.</summary>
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

    /// <inheritdoc />
    public async Task<Result<TokenResponse>> Handle(
        CustomerAccountLoginCommand request,
        CancellationToken ct
    )
    {
        var customerAccount = await _customerAccountRepository.GetByUsernameOrEmailAsync(
            request.Username,
            ct
        );
        if (customerAccount == null)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await LogAttemptAsync(request.Username, false, "Invalid credentials", ct);
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        if (await ValidateOriginOrRejectAsync(request, customerAccount, ct) is { } originError)
            return originError;

        if (customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await LogAttemptAsync(
                request.Username,
                false,
                $"Account locked until {customerAccount.LockoutEnd:g}",
                ct
            );
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(
                    _l,
                    customerAccount.LockoutEnd
                )
            );
        }

        // Check tenant deactivation, soft-delete, and suspension FIRST (before IsActive)
        if (
            customerAccount.Tenant != null
            && (!customerAccount.Tenant.IsActive || customerAccount.Tenant.IsDeleted)
        )
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await LogAttemptAsync(request.Username, false, "Tenant deactivated", ct);
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        }

        // Suspension deactivates customer accounts, so show the real reason
        if (customerAccount.Tenant != null && customerAccount.Tenant.IsSuspended)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            var isCanceled = customerAccount.Tenant.SuspensionType == "Canceled";
            var reason = customerAccount.Tenant.SuspensionReason;
            var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
            var message = string.IsNullOrEmpty(reason) ? _l[locKey] : $"{_l[locKey]} — {reason}";

            await LogAttemptAsync(
                request.Username,
                false,
                $"Tenant is {customerAccount.Tenant.SuspensionType}",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, message);
        }

        if (!customerAccount.IsActive || !customerAccount.IsAccountActivated)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await LogAttemptAsync(
                request.Username,
                false,
                customerAccount.IsActive ? "Account not activated" : "Account deactivated",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (
            await TenantSsoPolicyHelper.IsSsoOnlyTenantAsync(
                customerAccount.Tenant,
                customerAccount.TenantId,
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

        if (!customerAccount.VerifyPassword(request.Password, _passwordHasher.Verify))
        {
            var maxAttempts = Math.Max(1, _securityOptions.MaxFailedAttempts);
            var lockoutMinutes = Math.Max(1, _securityOptions.LockoutMinutes);
            if (_securityPolicyService is not null)
            {
                var policy = await _securityPolicyService.GetEffectivePolicyAsync(
                    customerAccount.TenantId != Guid.Empty ? customerAccount.TenantId : null,
                    ct
                );
                if (policy.Lockout.MaxAttempts > 0)
                    maxAttempts = policy.Lockout.MaxAttempts;
                if (policy.Lockout.LockoutMinutes > 0)
                    lockoutMinutes = policy.Lockout.LockoutMinutes;
            }

            customerAccount.RecordFailedAttempt(maxAttempts, lockoutMinutes);
            await _unitOfWork.SaveChangesAsync(ct);

            var locked =
                customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow;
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
                    CustomerAccount: customerAccount,
                    StaySignedIn: request.StaySignedIn,
                    DeviceInfo: request.DeviceInfo,
                    IpAddress: request.IpAddress,
                    EnforceMfaChallenge: true,
                    TwoFactorSource: "customer_account:login",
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

        if (customerAccount.IsTwoFactorEnabled)
        {
            var pendingToken = _twoFactorTickets is not null
                ? await _twoFactorTickets.IssueForCustomerAccountAsync(
                    customerAccount.Id,
                    "customer_account:login",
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

        await ApplyPasswordExpiryIfNeededAsync(customerAccount, ct);

        var now = DateTime.UtcNow;
        var accessToken = _jwtService.GenerateCustomerAccountToken(
            customerAccount.Id,
            customerAccount.Username,
            customerAccount.TenantId,
            mustChangePassword: customerAccount.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            CustomerAccountId = customerAccount.Id,
            TenantId = customerAccount.TenantId,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = request.StaySignedIn ? now.AddDays(7) : now.AddHours(24),
            AbsoluteExpiresAt = request.StaySignedIn ? now.AddDays(30) : now.AddHours(24),
            StaySignedIn = request.StaySignedIn,
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        customerAccount.LastLoginAt = now;
        customerAccount.ResetFailedAttempts();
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
            MustChangePassword: customerAccount.MustChangePassword
        );
    }
}
