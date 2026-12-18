using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command handler for <see cref="SendTestAccountNotificationCommand"/>.
/// Dispatches a real notification through <see cref="INotificationService"/> so the administrator
/// immediately sees a SignalR toast, navbar Bell badge increment, and email queue dispatch.
/// </summary>
public sealed class SendTestAccountNotificationCommandHandler
    : IRequestHandler<SendTestAccountNotificationCommand, Result<AccountNotificationsDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly INotificationService _notificationService;
    private readonly ISender _sender;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="SendTestAccountNotificationCommandHandler"/>.
    /// </summary>
    public SendTestAccountNotificationCommandHandler(
        ICurrentUser currentUser,
        INotificationService notificationService,
        ISender sender,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _notificationService = notificationService;
        _sender = sender;
        _l = localizer;
    }

    /// <summary>
    /// Sends a verification notification to the current administrator and returns the refreshed summary.
    /// </summary>
    public async Task<Result<AccountNotificationsDto>> Handle(
        SendTestAccountNotificationCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        if (_currentUser.IsImpersonating)
        {
            var msg = _l["auth.impersonationWriteForbidden"];
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                string.IsNullOrWhiteSpace(msg)
                || string.Equals(msg, "auth.impersonationWriteForbidden", StringComparison.Ordinal)
                    ? "Test account notifications cannot be dispatched while impersonating another admin."
                    : msg
            );
        }

        var category = Enum.TryParse<NotificationCategory>(request.Category, true, out var parsed)
            ? parsed
            : NotificationCategory.Security;

        var type =
            category == NotificationCategory.Security
                ? NotificationType.Info
                : NotificationType.Success;

        await _notificationService.SendAsync(
            "SCRIPE Live Enterprise Alert Verification",
            $"Real-time SignalR NotificationHub & Email Queue verification dispatched at {DateTime.UtcNow:HH:mm:ss} UTC.",
            type,
            NotificationTarget.User,
            userId: adminId,
            tenantId: _currentUser.TenantId,
            category: category,
            actionUrl: "/account/notifications",
            ct: ct
        );

        return await _sender.Send(new GetAccountNotificationsQuery(), ct);
    }
}
