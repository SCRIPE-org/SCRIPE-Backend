using System.Text.Json;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handles <see cref="ForceChangePasswordCommand"/> by enforcing tenant/platform password policy,
/// rejecting reuse of the current password, clearing <c>MustChangePassword</c>, and rotating
/// access/refresh tokens in the same active session without forcing logout.
/// </summary>
public sealed partial class ForceChangePasswordCommandHandler
    : IRequestHandler<ForceChangePasswordCommand, Result<TokenResponse>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITenantPasswordValidator _passwordValidator;
    private readonly IUserSecurityService _userSecurityService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly IJwtService _jwtService;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly ILogger<ForceChangePasswordCommandHandler> _logger;
    private readonly IAccountRevocationCache? _accountRevocationCache;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly IUserPasskeyRepository? _userPasskeyRepository;
    private readonly IPasswordMutationService? _passwordMutationService;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="ForceChangePasswordCommandHandler"/> class.
    /// </summary>
    public ForceChangePasswordCommandHandler(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IPasswordHasher passwordHasher,
        ITenantPasswordValidator passwordValidator,
        IUserSecurityService userSecurityService,
        IUserPermissionCache permissionCache,
        IJwtService jwtService,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        IMapper mapper,
        ILocalizer l,
        ILogger<ForceChangePasswordCommandHandler> logger,
        IAccountRevocationCache? accountRevocationCache = null,
        ISecurityPolicyService? securityPolicyService = null,
        IUserPasskeyRepository? userPasskeyRepository = null,
        IPasswordMutationService? passwordMutationService = null,
        ISessionIssuerService? sessionIssuerService = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _currentUser = currentUser;
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _passwordHasher = passwordHasher;
        _passwordValidator = passwordValidator;
        _userSecurityService = userSecurityService;
        _permissionCache = permissionCache;
        _jwtService = jwtService;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _mapper = mapper;
        _l = l;
        _logger = logger;
        _accountRevocationCache = accountRevocationCache;
        _securityPolicyService = securityPolicyService;
        _userPasskeyRepository = userPasskeyRepository;
        _passwordMutationService = passwordMutationService;
        _sessionIssuerService = sessionIssuerService;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Validates and persists the replacement password, clears <c>MustChangePassword</c>,
    /// and returns a refreshed <see cref="TokenResponse"/> without the <c>mcp</c> restriction.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        ForceChangePasswordCommand request,
        CancellationToken ct
    )
    {
        if (!_currentUser.Id.HasValue || _currentUser.Id.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["auth.notAuthenticated"]);
        }

        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
            );
        }

        var user =
            await _userRepository.GetByIdTrackedIgnoreFiltersAsync(_currentUser.Id.Value, ct)
            ?? await _userRepository.GetByIdAsync(_currentUser.Id.Value, ct);
        if (user is null || user.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        if (!user.IsActive)
        {
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.accountDeactivated"]);
        }

        if (!user.IsAccountActivated)
        {
            return Error.Unauthorized(
                ErrorCodes.InvalidCredentials,
                _l["auth.accountNotActivated"]
            );
        }

        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
            );
        }

        if (!user.MustChangePassword)
        {
            return Error.Forbidden(
                "Identity.MustChangePasswordNotRequired",
                "Forced password change is only permitted when MustChangePassword is required."
            );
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
            return Error.Forbidden(
                TenantSsoPolicyHelper.SsoRequiredErrorCode,
                "Single Sign-On (SSO) is required for this workspace. Local password changes are disabled."
            );
        }

        if (!string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "New password and confirmation password must match."
            );
        }

        if (
            !string.IsNullOrEmpty(user.PasswordHash)
            && _passwordHasher.Verify(request.NewPassword, user.PasswordHash)
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "New password must differ from your current password."
            );
        }

        var userWithRoles = await _userRepository.GetWithRolesAsync(user.Id, ct);
        if (userWithRoles is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        if (userWithRoles.Tenant is { IsActive: false } or { IsDeleted: true })
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        }

        if (userWithRoles.Tenant is { IsSuspended: true })
        {
            var locKey =
                userWithRoles.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        var policyTenantId =
            user.TenantId
            ?? userWithRoles.UserRoles.FirstOrDefault(ar => ar.TenantId.HasValue)?.TenantId;

        if (_passwordMutationService is null)
        {
            var passwordResult = await _passwordValidator.ValidateAsync(
                request.NewPassword,
                policyTenantId,
                ct
            );
            if (passwordResult.IsFailure)
            {
                return passwordResult.Error;
            }

            user.PasswordHash = _passwordHasher.Hash(request.NewPassword);
            user.PasswordLastChanged = DateTime.UtcNow;
            user.MustChangePassword = false;
            user.FailedLoginAttempts = 0;
            user.LockoutEnd = null;
        }

        return await RotateSessionAndIssueTokensAsync(
            user,
            userWithRoles,
            policyTenantId,
            request,
            ct
        );
    }
}
