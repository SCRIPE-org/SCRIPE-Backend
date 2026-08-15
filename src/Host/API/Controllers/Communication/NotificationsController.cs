
using API.Extensions;
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Notification.Commands;
using Core.Application.Features.Notification.Queries;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Features.Notification.Queries;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Notification endpoints for managing user notifications, unread counts, and preferences.
/// Hosted by Identity module — notification data lives in IdentityDbContext.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[AdminOnly]
[EnableRateLimiting("per-user")]
[BelongsToModule("Communication")]
public class NotificationsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public NotificationsController(
        ISender mediator,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _mediator = mediator;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    // ─── Queries ──────────────────────────────────────────────────

    /// <summary>
    /// Get paginated notifications for the current user.
    /// </summary>
    [HttpGet]
    [PermissionRequired("notifications.view")]
    [ProducesResponseType(typeof(NotificationListResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetNotifications(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] bool? isRead = null,
        [FromQuery] string? category = null
    )
    {
        pageSize = Math.Min(pageSize, 100);
        Core.Domain.Enums.NotificationCategory? cat = null;
        if (
            !string.IsNullOrEmpty(category)
            && Enum.TryParse<Core.Domain.Enums.NotificationCategory>(category, true, out var parsed)
        )
        {
            cat = parsed;
        }

        var result = await _mediator.Send(
            new GetNotificationsQuery(_currentUser.Id!.Value, page, pageSize, isRead, cat)
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get unread notification count for the bell badge.
    /// </summary>
    [HttpGet("unread-count")]
    [PermissionRequired("notifications.view")]
    [ProducesResponseType(typeof(UnreadCountResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUnreadCount()
    {
        var result = await _mediator.Send(new GetUnreadCountQuery(_currentUser.Id!.Value));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get notification preferences for the current user.
    /// </summary>
    [HttpGet("preferences")]
    [PermissionRequired("notifications.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<NotificationPreferenceResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetPreferences()
    {
        var result = await _mediator.Send(new GetPreferencesQuery(_currentUser.Id!.Value));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ─── Commands ─────────────────────────────────────────────────

    /// <summary>
    /// Search admins and roles for the notification sender autocomplete.
    /// </summary>
    [HttpGet("search-targets")]
    [PermissionRequired("notifications.create")]
    [ProducesResponseType(typeof(IReadOnlyList<NotificationTargetResult>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchTargets([FromQuery] string search)
    {
        var result = await _mediator.Send(new SearchNotificationTargetsQuery(search));
        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Send a notification (admin/system use).
    /// </summary>
    [HttpPost("send")]
    [PermissionRequired("notifications.create")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SendNotification([FromBody] SendNotificationRequest request)
    {
        // Decrypt encrypted UserId from frontend
        Guid? userId = null;
        if (!string.IsNullOrEmpty(request.UserId))
            userId = _idEncryption.TryDecrypt(request.UserId);

        var result = await _mediator.Send(
            new SendNotificationCommand(
                request.Title,
                request.Body,
                request.Target,
                userId,
                request.TenantId,
                request.Type,
                request.Category,
                request.ActionUrl,
                request.MetadataJson
            )
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Mark a single notification as read.
    /// </summary>
    [HttpPatch("{id}/read")]
    [PermissionRequired("notifications.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> MarkAsRead(string id)
    {
        var result = await _mediator.Send(new MarkAsReadCommand(id, _currentUser.Id!.Value));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Mark all notifications as read for the current user.
    /// </summary>
    [HttpPatch("read-all")]
    [PermissionRequired("notifications.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkAllAsRead()
    {
        var result = await _mediator.Send(new MarkAllAsReadCommand(_currentUser.Id!.Value));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a notification.
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("notifications.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeleteNotification(string id)
    {
        var result = await _mediator.Send(new DeleteNotificationCommand(id, _currentUser.Id!.Value));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update notification preferences for the current user.
    /// </summary>
    [HttpPut("preferences")]
    [PermissionRequired("notifications.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdatePreferences([FromBody] UpdatePreferencesRequest request)
    {
        var result = await _mediator.Send(
            new UpdatePreferencesCommand(_currentUser.Id!.Value, request.Preferences)
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
