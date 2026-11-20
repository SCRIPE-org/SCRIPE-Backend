using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Handles <see cref="DeactivateAccountCommand"/> atomically inside the Sudo-protected pipeline so
/// zero dossier state is mutated when cryptographic Sudo verification fails or principal guardrails block deactivation.
/// </summary>
public sealed class DeactivateAccountCommandHandler
    : IRequestHandler<DeactivateAccountCommand, Result>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly INotificationService? _notificationService;
    private readonly IMemoryCache? _cache;
    private readonly IAccountRevocationCache? _revocationCache;
    private readonly IAuditHubSubscriptionRegistry? _auditHubSubscriptions;
    private readonly ISudoService? _sudoService;
    private readonly ILogger<DeactivateAccountCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="DeactivateAccountCommandHandler"/>.
    /// </summary>
    public DeactivateAccountCommandHandler(
        ICurrentUser currentUser,
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        INotificationService? notificationService = null,
        IMemoryCache? cache = null,
        IAccountRevocationCache? revocationCache = null,
        IAuditHubSubscriptionRegistry? auditHubSubscriptions = null,
        ISudoService? sudoService = null,
        ILogger<DeactivateAccountCommandHandler>? logger = null
    )
    {
        _currentUser = currentUser;
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _idEncryption = idEncryption;
        _l = localizer;
        _notificationService = notificationService;
        _cache = cache;
        _revocationCache = revocationCache;
        _auditHubSubscriptions = auditHubSubscriptions;
        _sudoService = sudoService;
        _logger = logger;
    }

    /// <summary>
    /// Validates principal ownership guardrails, marks the admin unavailable for operations,
    /// and revokes all active tokens and SignalR subscriptions atomically.
    /// </summary>
    public async Task<Result> Handle(DeactivateAccountCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is not Guid callerId || callerId == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        if (request.AdminId != callerId)
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Cannot deactivate another administrator account."
            );

        var adminWithRoles = await _adminRepository.GetWithRolesAsync(callerId, ct);
        var trackedAdmin = await _adminRepository.GetByIdAsync(callerId, ct) ?? adminWithRoles;
        if (trackedAdmin is null || trackedAdmin.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var roleGraphAdmin = adminWithRoles ?? trackedAdmin;
        var principalContext = await new AccountPrincipalContextResolver(
            _sovereignRepository,
            _idEncryption,
            _currentUser
        ).ResolveAsync(roleGraphAdmin, ct);

        var memberships = await _sovereignRepository.GetClubMembershipsAsync(callerId, ct) ?? [];

        if (
            principalContext.IsSolePrimaryOwner
            || principalContext.HasStandingRootAuthority
            || memberships.Any(static m => m.IsPrimary)
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Sole Owner / Standing Sovereign Root Guardrail: Transfer primary ownership or standing root authority before deactivating this account."
            );
        }

        trackedAdmin.IsAvailableForOperations = false;
        trackedAdmin.AdvanceRowVersion();

        await _refreshTokenRepository.RevokeAllForAdminAsync(
            callerId,
            "Account deactivated and all active sessions revoked",
            ct
        );
        await _unitOfWork.SaveChangesAsync(ct);

        _cache?.Remove(
            $"admin:principal:{callerId}:{trackedAdmin.TenantId?.ToString() ?? "platform"}"
        );
        if (trackedAdmin.TenantId.HasValue)
            _cache?.Remove($"admin:principal:{callerId}:platform");

        if (_revocationCache is not null)
            await _revocationCache.MarkRevokedAsync(callerId, ct);

        _auditHubSubscriptions?.RequestAdminRevocation(callerId);

        if (_sudoService is not null)
            await _sudoService.LockAsync(callerId, ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.ProfileUpdated,
            JsonSerializer.Serialize(
                new
                {
                    AdminId = callerId,
                    Action = "AccountDeactivated",
                    RevokedSessions = true,
                    RevokedTimestampUtc = DateTime.UtcNow,
                }
            ),
            ct
        );

        if (_notificationService is not null)
        {
            try
            {
                await _notificationService.SendAsync(
                    "Account Deactivated & Sessions Revoked",
                    "Your administrator account was marked unavailable for operations and all active sessions were revoked.",
                    NotificationType.Warning,
                    NotificationTarget.User,
                    userId: callerId,
                    tenantId: trackedAdmin.TenantId,
                    category: NotificationCategory.Security,
                    actionUrl: "/account/dossier",
                    ct: ct
                );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger?.LogWarning(
                    ex,
                    "Post-commit account deactivation notification failed for admin {AdminId}.",
                    callerId
                );
            }
        }

        return Result.Success();
    }
}
