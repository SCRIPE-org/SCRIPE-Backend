using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for PUT /api/v1/account/notifications.
/// Persists channel preferences and Quiet Hours directly into INotificationPreferenceRepository.
/// </summary>
public sealed record UpdateAccountNotificationsCommand(UpdateAccountNotificationsRequest Payload)
    : ICommand<AccountNotificationsDto>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}




