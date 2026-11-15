namespace Identity.Application.Features.Notification.Queries;

/// <summary>
/// Unified search result for notification target autocomplete.
/// Can represent an Admin or a Role.
/// </summary>
/// <param name="Id">The encrypted target identifier.</param>
/// <param name="Name">The display name or username of the target.</param>
/// <param name="Type">The target type (<c>Admin</c> or <c>Role</c>).</param>
public sealed record NotificationTargetResult(
    string Id,
    string Name,
    string Type
);
