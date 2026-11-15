using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Features.Notification.Queries;

/// <summary>
/// Search admins by username + roles by name for the notification sender autocomplete.
/// </summary>
/// <param name="Search">The search query text.</param>
public sealed record SearchNotificationTargetsQuery(string Search)
    : IQuery<Result<IReadOnlyList<NotificationTargetResult>>>;
