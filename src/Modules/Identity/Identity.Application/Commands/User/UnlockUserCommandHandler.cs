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
/// Handler for <see cref="UnlockUserCommand"/> — clears lockout counters within tenant data scope,
/// records a security audit trail entry, and notifies the unlocked user.
/// </summary>
public sealed class UnlockUserCommandHandler : IRequestHandler<UnlockUserCommand, Result>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;
    private readonly IAuditService? _auditService;
    private readonly INotificationService? _notificationService;
    private readonly IEmailSender? _emailSender;
    private readonly ILogger<UnlockUserCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="UnlockUserCommandHandler"/> class.
    /// </summary>
    public UnlockUserCommandHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ILocalizer localizer,
        ICurrentUser? currentUser = null,
        IAuditService? auditService = null,
        INotificationService? notificationService = null,
        IEmailSender? emailSender = null,
        ILogger<UnlockUserCommandHandler>? logger = null
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _l = localizer;
        _currentUser = currentUser;
        _auditService = auditService;
        _notificationService = notificationService;
        _emailSender = emailSender;
        _logger = logger;
    }

    /// <summary>
    /// Handles the unlock user operation.
    /// </summary>
    public async Task<Result> Handle(UnlockUserCommand request, CancellationToken ct)
    {
        if (_currentUser?.IsImpersonating == true)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
            );
        }

        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("user") }]
            );
        }
        var id = idDecrypted.Value;

        var user = await _userRepository.GetByIdAsync(id, ct);
        if (user == null || user.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.unlock",
            ct
        );
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(user.TenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        var normalizedReason = string.IsNullOrWhiteSpace(request.Reason)
            ? null
            : request.Reason.Trim();

        user.LockoutEnd = null;
        user.FailedLoginAttempts = 0;
        await _unitOfWork.SaveChangesAsync(ct);

        if (_auditService is not null)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.UserUnlockedByAdmin,
                JsonSerializer.Serialize(
                    new
                    {
                        TargetUserId = user.Id,
                        TargetTenantId = user.TenantId,
                        ActorAdminId = _currentUser?.Id,
                        Reason = normalizedReason,
                    }
                ),
                ct
            );
        }

        if (_notificationService is not null)
        {
            try
            {
                await _notificationService.SendAsync(
                    "Account Unlocked",
                    "Your account lockout was cleared by an administrator.",
                    NotificationType.Info,
                    NotificationTarget.User,
                    userId: user.Id,
                    tenantId: user.TenantId,
                    category: NotificationCategory.Security,
                    actionUrl: "/account/security",
                    ct: ct
                );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger?.LogWarning(
                    ex,
                    "Failed to dispatch unlock notification for user {UserId}.",
                    user.Id
                );
            }
        }

        if (_emailSender is not null && !string.IsNullOrWhiteSpace(user.Email))
        {
            try
            {
                await _emailSender
                    .ForRole(EmailSenderRole.Security)
                    .SendEmailAsync(
                        user.Email,
                        "Your SCRIPE account lockout has been lifted",
                        "<p>An administrator has unlocked your SCRIPE account. If you did not request this action, please contact your workspace administrator immediately.</p>",
                        ct
                    );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger?.LogWarning(
                    ex,
                    "Failed to dispatch unlock email for user {UserId}.",
                    user.Id
                );
            }
        }

        return Result.Success();
    }
}
