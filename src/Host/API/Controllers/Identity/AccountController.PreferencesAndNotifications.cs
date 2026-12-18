using API.Extensions;
using global::Identity.Application.Commands.Account;
using global::Identity.Application.DTOs.Account;
using global::Identity.Application.Queries.Account;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Workstation preferences and alert rule endpoints for <see cref="AccountController"/>.
/// </summary>
public sealed partial class AccountController
{
    /// <summary>
    /// Retrieves workstation theme, density, hotkeys, presets, and regional preferences.
    /// </summary>
    [HttpGet("preferences")]
    [ProducesResponseType(typeof(AccountPreferencesDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetPreferences(CancellationToken ct) =>
        SendResult(new GetAccountPreferencesQuery(), ct);

    /// <summary>
    /// Updates workstation and regional preferences with optimistic concurrency protection.
    /// </summary>
    [HttpPut("preferences")]
    [ProducesResponseType(typeof(AccountPreferencesDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdatePreferences(
        [FromBody] UpdateAccountPreferencesRequest request,
        CancellationToken ct
    ) =>
        SendIdempotentResult(
            new UpdateAccountPreferencesCommand(request) { RowVersion = request.RowVersion },
            ct
        );

    /// <summary>
    /// Atomically updates S05 global record display defaults or a single registry override without
    /// clobbering unrelated personal preferences or Saved Views.
    /// </summary>
    [HttpPatch("preferences/record-display")]
    [ProducesResponseType(typeof(AccountPreferencesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> PatchRecordDisplayPreferences(
        [FromBody] PatchAccountRecordDisplayPreferencesRequest request,
        CancellationToken ct
    ) =>
        SendIdempotentResult(
            new PatchAccountRecordDisplayPreferencesCommand(request)
            {
                RowVersion = request.RowVersion,
            },
            ct
        );

    /// <summary>
    /// Retrieves notification channel rules, quiet hours settings, and recent alert items.
    /// </summary>
    [HttpGet("notifications")]
    [ProducesResponseType(typeof(AccountNotificationsDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetNotifications(CancellationToken ct) =>
        SendResult(new GetAccountNotificationsQuery(), ct);

    /// <summary>
    /// Updates notification channel rules and quiet hours with optimistic concurrency protection.
    /// </summary>
    [HttpPut("notifications")]
    [ProducesResponseType(typeof(AccountNotificationsDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateNotifications(
        [FromBody] UpdateAccountNotificationsRequest request,
        CancellationToken ct
    ) =>
        SendIdempotentResult(
            new UpdateAccountNotificationsCommand(request) { RowVersion = request.RowVersion },
            ct
        );

    /// <summary>
    /// Dispatches a live verification notification across SignalR and email delivery pipelines.
    /// </summary>
    [HttpPost("notifications/test")]
    [ProducesResponseType(typeof(AccountNotificationsDto), StatusCodes.Status200OK)]
    public Task<IActionResult> SendTestNotification(
        [FromBody] SendTestAccountNotificationRequest? request,
        CancellationToken ct
    ) =>
        SendIdempotentResult(
            new SendTestAccountNotificationCommand(request?.Category ?? "Security"),
            ct
        );

    /// <summary>
    /// Marks a specific notification entry as read for the current administrator.
    /// </summary>
    [HttpPatch("notifications/{id}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkNotificationAsRead(string id, CancellationToken ct)
    {
        if (!TryGetAdminId(out var userId))
            return Unauthorized();

        var result = await _sender.Send(
            new Core.Application.Features.Notification.Commands.MarkAsReadCommand(id, userId),
            ct
        );
        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        if (result.IsReplay())
            this.MarkIdempotentReplay();

        return NoContent();
    }

    /// <summary>
    /// Marks all notifications as read for the current administrator.
    /// </summary>
    [HttpPatch("notifications/read-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkAllNotificationsAsRead(CancellationToken ct)
    {
        if (!TryGetAdminId(out var userId))
            return Unauthorized();

        var result = await _sender.Send(
            new Core.Application.Features.Notification.Commands.MarkAllAsReadCommand(userId),
            ct
        );
        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        if (result.IsReplay())
            this.MarkIdempotentReplay();

        return NoContent();
    }

    /// <summary>
    /// Deletes a specific notification item owned by the current administrator.
    /// </summary>
    [HttpDelete("notifications/{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteNotificationItem(string id, CancellationToken ct)
    {
        if (!TryGetAdminId(out var userId))
            return Unauthorized();

        var result = await _sender.Send(
            new Core.Application.Features.Notification.Commands.DeleteNotificationCommand(
                id,
                userId
            ),
            ct
        );
        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        if (result.IsReplay())
            this.MarkIdempotentReplay();

        return NoContent();
    }
}
