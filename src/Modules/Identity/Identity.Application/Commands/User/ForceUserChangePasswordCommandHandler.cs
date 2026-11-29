using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

/// <summary>
/// Completes a forced first-login password change for an end-user authenticated with <c>mcp=true</c>,
/// revoking prior sessions and rotating tokens in-place (advancing to <c>mfa_enroll=true</c> if required).
/// </summary>
public sealed class ForceUserChangePasswordCommandHandler
    : IRequestHandler<ForceUserChangePasswordCommand, Result<TokenResponse>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IPasswordMutationService _passwordMutationService;
    private readonly ISessionIssuerService _sessionIssuerService;
    private readonly ILocalizer _l;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="ForceUserChangePasswordCommandHandler"/> class.
    /// </summary>
    public ForceUserChangePasswordCommandHandler(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IPasswordMutationService passwordMutationService,
        ISessionIssuerService sessionIssuerService,
        ILocalizer localizer,
        ISecurityPolicyService? securityPolicyService = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _currentUser = currentUser;
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _refreshTokenRepository = refreshTokenRepository;
        _unitOfWork = unitOfWork;
        _passwordMutationService = passwordMutationService;
        _sessionIssuerService = sessionIssuerService;
        _l = localizer;
        _securityPolicyService = securityPolicyService;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Validates and commits the forced replacement password and rotates user tokens in-place.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        ForceUserChangePasswordCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not { } userId || userId == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["auth.notAuthenticated"]);

        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
            );
        }

        if (!string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "New password and confirmation password must match."
            );
        }

        var user = await _userRepository.GetByIdTrackedWithTenantAsync(userId, ct);
        if (user is null || user.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        var healthError = UserPasswordRotationHelper.ValidateUserAccountHealth(user, _l);
        if (healthError is not null)
            return healthError;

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

        if (
            !string.IsNullOrEmpty(user.PasswordHash)
            && _passwordHasher.Verify(request.NewPassword, user.PasswordHash)
        )
        {
            return Error.Validation(ErrorCodes.PasswordHistoryReuse, _l["password.sameAsCurrent"]);
        }

        return await UserPasswordRotationHelper.MutateAndRotateSessionAsync(
            user,
            request.NewPassword,
            PasswordMutationKind.ForceChange,
            request.RefreshToken,
            request.DeviceInfo,
            request.IpAddress,
            _passwordMutationService,
            _sessionIssuerService,
            _refreshTokenRepository,
            _unitOfWork,
            _l,
            ct
        );
    }
}
