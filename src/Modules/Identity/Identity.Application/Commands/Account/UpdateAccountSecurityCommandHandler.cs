using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command handler for <see cref="UpdateAccountSecurityCommand"/>.
/// </summary>
public sealed class UpdateAccountSecurityCommandHandler
    : IRequestHandler<UpdateAccountSecurityCommand, Result<AccountSecurityDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ISender _sender;
    private readonly ILocalizer _l;
    private readonly INotificationService? _notificationService;
    private readonly IAccountRevocationCache? _revocationCache;
    private readonly IAuditHubSubscriptionRegistry? _auditHubSubscriptions;
    private readonly ISudoService? _sudoService;
    private readonly IAdminCidrAllowlistEvaluator? _cidrEvaluator;
    private readonly ILogger<UpdateAccountSecurityCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateAccountSecurityCommandHandler"/>.
    /// </summary>
    public UpdateAccountSecurityCommandHandler(
        ICurrentUser currentUser,
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ISender sender,
        ILocalizer localizer,
        INotificationService? notificationService = null,
        IAccountRevocationCache? revocationCache = null,
        IAuditHubSubscriptionRegistry? auditHubSubscriptions = null,
        ISudoService? sudoService = null,
        ILogger<UpdateAccountSecurityCommandHandler>? logger = null,
        IAdminCidrAllowlistEvaluator? cidrEvaluator = null
    )
    {
        _currentUser = currentUser;
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _sender = sender;
        _l = localizer;
        _notificationService = notificationService;
        _revocationCache = revocationCache;
        _auditHubSubscriptions = auditHubSubscriptions;
        _sudoService = sudoService;
        _logger = logger;
        _cidrEvaluator = cidrEvaluator;
    }

    /// <summary>
    /// Executes Sudo elevation, IP CIDR allowlist updates, or emergency lockdown after validating concurrency.
    /// </summary>
    public async Task<Result<AccountSecurityDto>> Handle(
        UpdateAccountSecurityCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        if (admin is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var p = request.Payload;
        var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(
            adminId,
            admin.TenantId,
            ct
        );

        var expectedRowVersion = p.RowVersion ?? request.RowVersion;
        if (
            expectedRowVersion is { Length: > 0 }
            && !AccountConcurrencyHelper.MatchesVersion(secProfile.RowVersion, expectedRowVersion)
        )
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "CONFLICT: Your security profile was modified by another session. Please refresh and retry."
            );
        }

        if (p.ElevateSudo)
        {
            await _auditService.LogSecurityEventAsync(
                "Account.SudoDirectElevationBlocked",
                JsonSerializer.Serialize(new { AdminId = adminId }),
                ct
            );
            return Error.Forbidden(
                "Identity.SudoEndpointRequired",
                "Direct Sudo elevation via PUT /api/v1/account/security is disabled. Verify via POST /api/v1/auth/sudo/verify."
            );
        }

        if (p.TriggerEmergencyLockdown)
        {
            var phrase = p.LockdownConfirmationPhrase?.Trim() ?? string.Empty;
            var matchesUsername = string.Equals(
                phrase,
                admin.Username,
                StringComparison.OrdinalIgnoreCase
            );
            var matchesLockdown = string.Equals(
                phrase,
                "LOCKDOWN",
                StringComparison.OrdinalIgnoreCase
            );

            if (!matchesUsername && !matchesLockdown)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Emergency Lockdown requires typing your exact username or 'LOCKDOWN'."
                );
            }

            await _refreshTokenRepository.RevokeAllForAdminAsync(
                adminId,
                "Emergency Account Lockdown triggered by administrator",
                ct
            );

            await _auditService.LogSecurityEventAsync(
                "Account.EmergencyLockdown",
                JsonSerializer.Serialize(
                    new
                    {
                        AdminId = adminId,
                        admin.Username,
                        ConfirmedBy = phrase,
                    }
                ),
                ct
            );
        }

        if (p.AllowedCidrs is not null)
        {
            // Anti-lockout guard: refuse to save a restrictive allowlist that locks out the
            // caller's own current IP address (unless empty / 0.0.0.0/0 / ::/0 wildcard).
            if (
                !CidrAllowlistMatcher.IsUnrestricted(p.AllowedCidrs)
                && CidrAllowlistMatcher.TryParseClientIp(_currentUser.IpAddress, out var callerIp)
                && !CidrAllowlistMatcher.MatchesAny(callerIp, p.AllowedCidrs)
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"Your current client IP '{_currentUser.IpAddress}' is not covered by the new CIDR allowlist. Add your current IP or '0.0.0.0/0' to avoid locking yourself out."
                );
            }

            secProfile.AllowedCidrsJson = JsonSerializer.Serialize(p.AllowedCidrs);
            await _auditService.LogSecurityEventAsync(
                "Account.AllowedCidrsUpdated",
                JsonSerializer.Serialize(new { AdminId = adminId, Cidrs = p.AllowedCidrs }),
                ct
            );
        }

        secProfile.AdvanceRowVersion();

        var conflict = await AccountConcurrencyHelper.SaveChangesOrConflictAsync(
            _unitOfWork,
            "Your security profile was modified by another session. Please refresh and retry.",
            ct
        );
        if (conflict is not null)
            return conflict;

        if (p.AllowedCidrs is not null)
            _cidrEvaluator?.Invalidate(adminId);

        if (p.TriggerEmergencyLockdown)
        {
            // Immediately invalidate all issued access tokens across all devices, drop live
            // audit stream subscriptions, and lock any active Sudo elevation on this session.
            _auditHubSubscriptions?.RequestAdminRevocation(adminId);
            if (_revocationCache is not null)
                await _revocationCache.MarkRevokedAsync(adminId, ct);
            if (_sudoService is not null)
                await _sudoService.LockAsync(adminId, ct);

            if (_notificationService is not null)
            {
                try
                {
                    await _notificationService.SendAsync(
                        "Emergency Account Lockdown Executed",
                        "All active sessions and refresh tokens for your administrative account were immediately revoked.",
                        NotificationType.Error,
                        NotificationTarget.User,
                        userId: adminId,
                        tenantId: admin.TenantId,
                        category: NotificationCategory.Security,
                        actionUrl: "/account/security",
                        ct: ct
                    );
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger?.LogWarning(
                        ex,
                        "Post-commit emergency lockdown notification failed for admin {AdminId}.",
                        adminId
                    );
                }
            }
        }

        return await _sender.Send(new GetAccountSecurityQuery(), ct);
    }
}
