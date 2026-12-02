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
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITenantPasswordValidator _passwordValidator;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IJwtService _jwtService;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly ILogger<ForceChangePasswordCommandHandler> _logger;
    private readonly IAccountRevocationCache? _accountRevocationCache;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly IAdminPasskeyRepository? _adminPasskeyRepository;
    private readonly IPasswordMutationService? _passwordMutationService;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="ForceChangePasswordCommandHandler"/> class.
    /// </summary>
    public ForceChangePasswordCommandHandler(
        ICurrentUser currentUser,
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IPasswordHasher passwordHasher,
        ITenantPasswordValidator passwordValidator,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IJwtService jwtService,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        IMapper mapper,
        ILocalizer l,
        ILogger<ForceChangePasswordCommandHandler> logger,
        IAccountRevocationCache? accountRevocationCache = null,
        ISecurityPolicyService? securityPolicyService = null,
        IAdminPasskeyRepository? adminPasskeyRepository = null,
        IPasswordMutationService? passwordMutationService = null,
        ISessionIssuerService? sessionIssuerService = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _currentUser = currentUser;
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _passwordHasher = passwordHasher;
        _passwordValidator = passwordValidator;
        _adminSecurityService = adminSecurityService;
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
        _adminPasskeyRepository = adminPasskeyRepository;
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

        var admin =
            await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(_currentUser.Id.Value, ct)
            ?? await _adminRepository.GetByIdAsync(_currentUser.Id.Value, ct);
        if (admin is null || admin.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (!admin.IsActive)
        {
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.accountDeactivated"]);
        }

        if (!admin.IsAccountActivated)
        {
            return Error.Unauthorized(
                ErrorCodes.InvalidCredentials,
                _l["auth.accountNotActivated"]
            );
        }

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, admin.LockoutEnd)
            );
        }

        if (!admin.MustChangePassword)
        {
            return Error.Forbidden(
                "Identity.MustChangePasswordNotRequired",
                "Forced password change is only permitted when MustChangePassword is required."
            );
        }

        if (
            await TenantSsoPolicyHelper.IsSsoOnlyTenantAsync(
                admin.Tenant,
                admin.TenantId,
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
            !string.IsNullOrEmpty(admin.PasswordHash)
            && _passwordHasher.Verify(request.NewPassword, admin.PasswordHash)
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "New password must differ from your current password."
            );
        }

        var adminWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (adminWithRoles.Tenant is { IsActive: false } or { IsDeleted: true })
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        }

        if (adminWithRoles.Tenant is { IsSuspended: true })
        {
            var locKey =
                adminWithRoles.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        var policyTenantId =
            admin.TenantId
            ?? adminWithRoles.AdminRoles.FirstOrDefault(ar => ar.TenantId.HasValue)?.TenantId;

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

            admin.PasswordHash = _passwordHasher.Hash(request.NewPassword);
            admin.PasswordLastChanged = DateTime.UtcNow;
            admin.MustChangePassword = false;
            admin.FailedLoginAttempts = 0;
            admin.LockoutEnd = null;
        }

        return await RotateSessionAndIssueTokensAsync(
            admin,
            adminWithRoles,
            policyTenantId,
            request,
            ct
        );
    }
}
