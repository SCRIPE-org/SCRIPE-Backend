using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using DomainUser = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.User;

/// <summary>
/// Handles <see cref="ChangeUserPasswordCommand"/>: enforces non-impersonation, data scope,
/// current password + serialized TOTP/backup-code verification with lockout tracking, authoritative
/// password policy/history mutation, sibling session revocation, and in-place session rotation.
/// </summary>
public sealed partial class ChangeUserPasswordCommandHandler
    : IRequestHandler<ChangeUserPasswordCommand, Result<TokenResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAuditService _auditService;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAccountRevocationCache _revocationCache;
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<ChangeUserPasswordCommandHandler> _logger;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly INotificationService? _notificationService;
    private readonly IPasswordMutationService? _passwordMutationService;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly IDistributedLock? _distributedLock;
    private readonly IDistributedCache? _distributedCache;
    private readonly ISudoService? _sudoService;
    private readonly IUserPasskeyRepository? _passkeyRepository;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeUserPasswordCommandHandler"/> class.
    /// </summary>
    public ChangeUserPasswordCommandHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IPasswordHasher passwordHasher,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IAuditService auditService,
        IRefreshTokenRepository refreshTokenRepository,
        IAccountRevocationCache revocationCache,
        IAuditHubSubscriptionRegistry auditHubSubscriptions,
        IEmailSender emailSender,
        ILogger<ChangeUserPasswordCommandHandler> logger,
        ILocalizer localizer,
        ICurrentUser currentUser,
        INotificationService? notificationService = null,
        IPasswordMutationService? passwordMutationService = null,
        ISessionIssuerService? sessionIssuerService = null,
        ISecurityPolicyService? securityPolicyService = null,
        IDistributedLock? distributedLock = null,
        IDistributedCache? distributedCache = null,
        ISudoService? sudoService = null,
        IUserPasskeyRepository? passkeyRepository = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _passwordHasher = passwordHasher;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _auditService = auditService;
        _refreshTokenRepository = refreshTokenRepository;
        _revocationCache = revocationCache;
        _auditHubSubscriptions = auditHubSubscriptions;
        _emailSender = emailSender;
        _logger = logger;
        _l = localizer;
        _currentUser = currentUser;
        _notificationService = notificationService;
        _passwordMutationService = passwordMutationService;
        _sessionIssuerService = sessionIssuerService;
        _securityPolicyService = securityPolicyService;
        _distributedLock = distributedLock;
        _distributedCache = distributedCache;
        _sudoService = sudoService;
        _passkeyRepository = passkeyRepository;
        _tenantRepository = tenantRepository;
    }

    /// <inheritdoc />
    public async Task<Result<TokenResponse>> Handle(
        ChangeUserPasswordCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
            );
        }

        var idDecrypted = _idEncryption.TryDecrypt(request.UserId);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("user") }]
            );
        }

        var id = idDecrypted.Value;
        if (id != _currentUser.Id)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["user.canOnlyChangeOwnPassword"]);

        var userWithRoles = await _userRepository.GetWithRolesAsync(id, ct);
        if (userWithRoles == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        var scopeError = await ValidateDataScopeAsync(userWithRoles, ct);
        if (scopeError is not null)
            return scopeError;

        var policyTenantId =
            userWithRoles.TenantId
            ?? userWithRoles.UserRoles.FirstOrDefault(ar => ar.TenantId.HasValue)?.TenantId;

        await using var attemptLock = await TwoFactorAttemptLockHelper.AcquireAsync(
            "user",
            id,
            _distributedLock,
            ct
        );

        var targetUser =
            await _userRepository.GetByIdTrackedIgnoreFiltersAsync(id, ct) ?? userWithRoles;
        if (!ReferenceEquals(targetUser, userWithRoles))
        {
            targetUser.Tenant ??= userWithRoles.Tenant;
        }

        var healthError = ValidateUserHealth(targetUser);
        if (healthError is not null)
            return healthError;

        if (
            await TenantSsoPolicyHelper.IsSsoOnlyTenantAsync(
                targetUser.Tenant,
                targetUser.TenantId,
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

        var hasLocalPassword = !string.IsNullOrEmpty(targetUser.PasswordHash);
        if (
            hasLocalPassword
            && (
                string.IsNullOrEmpty(request.CurrentPassword)
                || !_passwordHasher.Verify(request.CurrentPassword, targetUser.PasswordHash!)
            )
        )
        {
            await AccountLockoutRecordingHelper.RecordUserFailureAsync(
                targetUser,
                policyTenantId,
                "Invalid current password on user password change",
                _securityPolicyService,
                _unitOfWork,
                _auditService,
                ct: ct
            );
            return Error.Validation(ErrorCodes.PasswordIncorrect, _l["password.incorrect"]);
        }

        var hasPasskey =
            _passkeyRepository is not null
            && (await _passkeyRepository.GetByUserIdAsync(id, ct)).Any(p => !p.IsDeleted);

        if (targetUser.IsTwoFactorEnabled)
        {
            var codeError = await VerifySecondFactorAsync(
                targetUser,
                policyTenantId,
                request.TwoFactorCode,
                allowPasskeySudoFallback: !hasLocalPassword && hasPasskey,
                ct: ct
            );
            if (codeError is not null)
                return codeError;
        }
        else if (!hasLocalPassword && hasPasskey && _sudoService is not null)
        {
            var sudo = await _sudoService.ValidateCurrentSessionElevationAsync(id, null, ct);
            if (!sudo.IsValid)
                return Error.Forbidden(
                    sudo.FailureCode ?? "Identity.SudoRequired",
                    sudo.FailureMessage
                        ?? "Cryptographic Sudo elevation is required for initial password setup."
                );
        }

        if (_passwordMutationService is not null && _sessionIssuerService is not null)
            return await RotateWithAuthoritativeServicesAsync(
                targetUser,
                userWithRoles,
                policyTenantId,
                request,
                ct
            );

        return await RotateLegacyFallbackAsync(targetUser, id, request.NewPassword, ct);
    }

    private Error? ValidateUserHealth(DomainUser user)
    {
        if (user.IsDeleted || !user.IsActive)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        if (!user.IsAccountActivated)
            return Error.Unauthorized(
                ErrorCodes.AccountNotActivated,
                _l["auth.accountNotActivated"]
            );
        if (user.Tenant is { IsActive: false } or { IsDeleted: true })
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        if (user.Tenant is { IsSuspended: true })
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);
        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
            );
        return null;
    }
}
