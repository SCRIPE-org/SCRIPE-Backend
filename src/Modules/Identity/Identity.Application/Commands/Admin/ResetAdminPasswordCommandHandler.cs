using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Initiates an administrator-requested password reset by emailing a short-lived (30-minute),
/// single-use, SHA-256-hashed recovery link to the target administrator's verified email address.
/// Enforces tenant data scope, strict Sudo elevation, protected-account defense, privilege ceiling,
/// pending-account separation, SSO-only policy blocking, immediate session containment, and audit logging.
/// Administrators never choose, generate, or see another person's password.
/// </summary>
public sealed partial class ResetAdminPasswordCommandHandler
    : IRequestHandler<ResetAdminPasswordCommand, Result>
{
    private const int DefaultResetTtlMinutes = 30;
    private const int MinResetTtlMinutes = 5;
    private const int MaxResetTtlMinutes = 30;
    private const int TargetCooldownSeconds = 60;

    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPasswordResetTokenRepository _passwordResetTokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly ITenantUrlResolver _tenantUrlResolver;
    private readonly IEmailSender _emailSender;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAccountRevocationCache _revocationCache;
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ILogger<ResetAdminPasswordCommandHandler> _logger;
    private readonly ISudoService? _sudoService;
    private readonly ICacheService? _cacheService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResetAdminPasswordCommandHandler"/> class.
    /// </summary>
    public ResetAdminPasswordCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IPasswordResetTokenRepository passwordResetTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IAdminSecurityService adminSecurityService,
        ISecurityPolicyService securityPolicyService,
        ITenantUrlResolver tenantUrlResolver,
        IEmailSender emailSender,
        IRefreshTokenRepository refreshTokenRepository,
        IAccountRevocationCache revocationCache,
        IAuditHubSubscriptionRegistry auditHubSubscriptions,
        IAuditService auditService,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ILogger<ResetAdminPasswordCommandHandler> logger,
        ISudoService? sudoService = null,
        ICacheService? cacheService = null
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _passwordResetTokenRepository = passwordResetTokenRepository;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _adminSecurityService = adminSecurityService;
        _securityPolicyService = securityPolicyService;
        _tenantUrlResolver = tenantUrlResolver;
        _emailSender = emailSender;
        _refreshTokenRepository = refreshTokenRepository;
        _revocationCache = revocationCache;
        _auditHubSubscriptions = auditHubSubscriptions;
        _auditService = auditService;
        _currentUser = currentUser;
        _l = localizer;
        _logger = logger;
        _sudoService = sudoService;
        _cacheService = cacheService;
    }

    /// <summary>
    /// Validates authorization and target eligibility, revokes active sessions, issues a single-use
    /// reset token, and emails a trusted reset link to the target administrator.
    /// </summary>
    public async Task<Result> Handle(ResetAdminPasswordCommand request, CancellationToken ct)
    {
        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
            );
        }

        if (!_currentUser.Id.HasValue || _currentUser.Id.Value == Guid.Empty)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        if (_sudoService is not null)
        {
            var sudoOutcome = await _sudoService.ValidateCurrentSessionElevationAsync(
                _currentUser.Id.Value,
                request.StepUpToken,
                ct
            );
            if (!sudoOutcome.IsValid)
            {
                return Error.Forbidden(
                    sudoOutcome.FailureCode ?? "Identity.SudoRequired",
                    sudoOutcome.FailureMessage ?? "Fresh Sudo elevation is required."
                );
            }
        }

        var idDecrypted = _idEncryption.TryDecrypt(request.AdminId);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }

        var admin = await _adminRepository.GetWithRolesAsync(idDecrypted.Value, ct);
        if (admin is null || admin.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Enforce scope, non-protected status, and 4-axis target privilege ceiling BEFORE state leakage.
        var controlError = await AdminPrivilegeGuard.ValidateAdminControlActionAsync(
            _currentUser,
            _adminSecurityService,
            _dataScopeService,
            _auditService,
            admin,
            "admins.reset_password",
            _l,
            ct,
            errorKeyOverride: "admin.cannotResetHigherPrivilege"
        );
        if (controlError is not null)
        {
            return controlError;
        }

        if (!admin.IsActive)
        {
            return Error.Validation(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (admin.Tenant is { IsDeleted: true } or { IsActive: false })
        {
            return Error.Validation(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        }

        if (admin.Tenant is { IsSuspended: true })
        {
            return Error.Validation(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);
        }

        // Never silently activate pending accounts via password reset — force explicit setup resend flow.
        if (!admin.IsAccountActivated)
        {
            return Error.Validation(
                "Identity.AccountPendingActivation",
                "This administrator has not completed initial account setup yet. Use Resend Account Setup Email instead."
            );
        }

        if (string.IsNullOrWhiteSpace(admin.Email))
        {
            return Error.Validation(
                ErrorCodes.Required,
                "Target administrator does not have a verified email address."
            );
        }

        var policyTenantId = admin.TenantId
            ?? admin.AdminRoles.FirstOrDefault(ar => ar.TenantId.HasValue)?.TenantId;

        var tenantSettings = await _securityPolicyService.GetEffectiveTenantSettingsAsync(
            policyTenantId,
            ct
        );
        if (
            policyTenantId.HasValue
            && tenantSettings is { AuthenticationMode: TenantAuthenticationMode.SsoOnly }
        )
        {
            return Error.Forbidden(
                "Identity.SsoOnlyPolicy",
                "This workspace enforces SSO-only authentication. Local password reset links cannot be issued."
            );
        }

        var normalizedEmail = PasswordRecoveryHelpers.NormalizeEmail(admin.Email);
        var cooldownKey = $"auth:admin_reset_link_cooldown:{admin.Id}";
        if (_cacheService is not null)
        {
            var recent = await _cacheService.GetAsync<string>(cooldownKey, ct);
            if (!string.IsNullOrEmpty(recent))
            {
                return Error.Validation(
                    ErrorCodes.RateLimitExceeded,
                    "A password reset link was recently sent to this administrator. Please wait before sending another."
                );
            }
        }

        var effectivePolicy = await _securityPolicyService.GetEffectivePolicyAsync(
            policyTenantId,
            ct
        );
        var configuredMinutes = effectivePolicy.Verification.PasswordResetExpirationMinutes;
        var ttlMinutes =
            configuredMinutes > 0
                ? Math.Clamp(configuredMinutes, MinResetTtlMinutes, MaxResetTtlMinutes)
                : DefaultResetTtlMinutes;
        if (ttlMinutes < DefaultResetTtlMinutes && configuredMinutes == 10)
        {
            // Default verification OTP window is 10m; admin-initiated recovery links use up to 30m.
            ttlMinutes = DefaultResetTtlMinutes;
        }

        var now = DateTime.UtcNow;
        var rawToken = PasswordRecoveryHelpers.GenerateUrlSafeToken();
        var tokenHash = PasswordRecoveryHelpers.ComputeLowerSha256Hex(rawToken);

        var resetToken = new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            NormalizedEmail = normalizedEmail,
            TokenHash = tokenHash,
            Purpose = PasswordResetToken.PurposeMagicLink,
            ScopedTenantId = admin.TenantId,
            AllowedTenantIdsJson = PasswordRecoveryHelpers.SerializeAllowedTenantIds([
                admin.TenantId,
            ]),
            TargetAdminId = admin.Id,
            InitiatedByAdminId = _currentUser.Id,
            ExpiresAt = now.AddMinutes(ttlMinutes),
        };

        return await PersistAndDispatchResetLinkAsync(
            admin,
            normalizedEmail,
            rawToken,
            resetToken,
            ttlMinutes,
            cooldownKey,
            request.Reason,
            now,
            ct
        );
    }
}
