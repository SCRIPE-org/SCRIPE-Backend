using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.User;

/// <summary>
/// Handles operator-initiated MFA recovery resets (<c>PWD-07</c>): enforces data scope,
/// protected-account barrier, privilege ceiling, disables TOTP/backup codes (and optionally
/// passkeys), forces MFA re-enrollment on next login, revokes all sessions/Sudo/SignalR caches,
/// logs an audit event, and notifies the affected operator via email.
/// </summary>
public sealed class ResetUserMfaCommandHandler : IRequestHandler<ResetUserMfaCommand, Result>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly IUserSecurityService _userSecurityService;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAccountRevocationCache _revocationCache;
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly IEmailSender _emailSender;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ILogger<ResetUserMfaCommandHandler> _logger;
    private readonly IUserPasskeyRepository? _passkeyRepository;
    private readonly ISudoService? _sudoService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResetUserMfaCommandHandler"/> class.
    /// </summary>
    public ResetUserMfaCommandHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        IUserSecurityService userSecurityService,
        IRefreshTokenRepository refreshTokenRepository,
        IAccountRevocationCache revocationCache,
        IAuditHubSubscriptionRegistry auditHubSubscriptions,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        IEmailSender emailSender,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ILogger<ResetUserMfaCommandHandler> logger,
        IUserPasskeyRepository? passkeyRepository = null,
        ISudoService? sudoService = null
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _userSecurityService = userSecurityService;
        _refreshTokenRepository = refreshTokenRepository;
        _revocationCache = revocationCache;
        _auditHubSubscriptions = auditHubSubscriptions;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _emailSender = emailSender;
        _currentUser = currentUser;
        _l = localizer;
        _logger = logger;
        _passkeyRepository = passkeyRepository;
        _sudoService = sudoService;
    }

    /// <inheritdoc />
    public async Task<Result> Handle(ResetUserMfaCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.UserId);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("user") }]
            );
        }
        var targetUserId = idDecrypted.Value;

        if (_currentUser.Id is null || _currentUser.Id == Guid.Empty)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);

        if (_currentUser.Id == targetUserId)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Use self-service 2FA management for your own account."
            );
        }

        var targetWithRoles = await _userRepository.GetWithRolesAsync(targetUserId, ct);
        if (targetWithRoles is null || targetWithRoles.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.update",
            ct
        );
        if (!UserMutationScopeGuard.CanMutateAccount(targetWithRoles, accessibleTenantIds))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        if (
            !_currentUser.IsSystemProtectedUser
            && !_currentUser.IsSuperUser
            && !_currentUser.HasPermissionForTenant("users.update", targetWithRoles.TenantId)
            && !_currentUser.HasPermission("users.update")
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        var guardError = await UserPrivilegeGuard.ValidateUserControlActionAsync(
            _currentUser,
            _userSecurityService,
            _dataScopeService,
            _auditService,
            targetWithRoles,
            "users.update",
            _l,
            ct
        );
        if (guardError is not null)
            return guardError;

        var user = await _userRepository.GetByIdTrackedIgnoreFiltersAsync(targetUserId, ct);
        if (user is null || user.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        var revokedPasskeyCount = 0;
        if (request.RevokePasskeys && _passkeyRepository is not null)
        {
            var passkeys = await _passkeyRepository.GetByUserIdAsync(user.Id, ct);
            var now = DateTime.UtcNow;
            foreach (var passkey in passkeys.Where(p => !p.IsDeleted))
            {
                passkey.IsDeleted = true;
                passkey.DeletedAt = now;
                _passkeyRepository.Update(passkey);
                revokedPasskeyCount++;
            }
        }

        user.DisableTwoFactor();
        user.RequireMfaReEnrollment = true;
        _userRepository.Update(user);

        await _refreshTokenRepository.RevokeAllForUserAsync(
            user.Id,
            "MFA reset by operator",
            ct
        );
        await _unitOfWork.SaveChangesAsync(ct);

        if (_sudoService is not null)
            await _sudoService.LockAsync(user.Id, ct);

        _auditHubSubscriptions.RequestUserRevocation(user.Id);
        await _revocationCache.MarkRevokedAsync(user.Id, ct);

        var normalizedReason = string.IsNullOrWhiteSpace(request.Reason)
            ? null
            : request.Reason.Trim();

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.TwoFactorResetByUser,
            JsonSerializer.Serialize(
                new
                {
                    TargetUserId = user.Id,
                    TargetTenantId = user.TenantId,
                    ActorUserId = _currentUser.Id,
                    RevokePasskeys = request.RevokePasskeys,
                    RevokedPasskeyCount = revokedPasskeyCount,
                    Reason = normalizedReason,
                }
            ),
            ct
        );

        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Security)
                .SendEmailAsync(
                    user.Email,
                    "Your SCRIPE Two-Factor Authentication was reset by an operator",
                    "<p>An operator has reset your Two-Factor Authentication settings. All active sessions have been revoked, and you will be required to configure a new MFA factor upon your next sign-in.</p>",
                    ct
                );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Failed to dispatch security notification email after MFA reset for user {UserId}.",
                user.Id
            );
        }

        return Result.Success();
    }
}
