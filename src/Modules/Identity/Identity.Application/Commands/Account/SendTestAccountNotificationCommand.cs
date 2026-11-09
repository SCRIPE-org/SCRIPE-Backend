using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for POST /api/v1/account/notifications/test.
/// Triggers a live SignalR notification + Bell badge increment + HTML email queue dispatch.
/// </summary>
public sealed record SendTestAccountNotificationCommand(string? Category = "Security")
    : ICommand<AccountNotificationsDto>,
        IIdempotentCommand,
        IRequireFeature
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Identity.Notifications.Enabled";
}
