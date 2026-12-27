using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Notification.Commands;
using Core.Application.Features.Notification.Queries;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Features.Notification.Queries;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Notification endpoints for reading user notifications, unread counts, delivery targets, and preferences.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
[BelongsToModule("Communication")]
public sealed class NotificationsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of the <see cref="NotificationsController"/> class.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender.</param>
    /// <param name="currentUser">The current authenticated user accessor.</param>
    /// <param name="idEncryption">The identifier encryption service.</param>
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
    /// Gets paginated notifications for the current authenticated user.
    /// </summary>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The number of notifications per page, clamped to 1..100.</param>
    /// <param name="isRead">Optional read-status filter.</param>
    /// <param name="category">Optional notification category filter.</param>
    /// <returns>A paginated list of user notifications.</returns>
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
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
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
    /// Gets the unread notification count for the current user's bell badge.
    /// </summary>
    /// <returns>The unread notification count payload.</returns>
    [HttpGet("unread-count")]
    [PermissionRequired("notifications.view")]
    [ProducesResponseType(typeof(UnreadCountResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUnreadCount()
    {
        var result = await _mediator.Send(new GetUnreadCountQuery(_currentUser.Id!.Value));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets notification channel and category preferences for the current user.
    /// </summary>
    /// <returns>The user's notification preference settings.</returns>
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
    /// Searches users and roles for the notification sender target autocomplete.
    /// </summary>
    /// <param name="search">The search text query.</param>
    /// <returns>A list of matching notification target recipients.</returns>
    [HttpGet("search-targets")]
    [PermissionRequired("notifications.create")]
    [ProducesResponseType(typeof(IReadOnlyList<NotificationTargetResult>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchTargets([FromQuery] string search)
    {
        var result = await _mediator.Send(new SearchNotificationTargetsQuery(search));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Sends a notification to targeted users, roles, or tenants.
    /// </summary>
    /// <param name="request">The notification composition and targeting payload.</param>
    /// <returns>No content when the notification is queued.</returns>
    [HttpPost("send")]
    [PermissionRequired("notifications.create")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SendNotification([FromBody] SendNotificationRequest request)
    {
        // Decrypt encrypted UserId and TenantId from frontend; fail closed on invalid tokens.
        Guid? userId = null;
        if (!string.IsNullOrWhiteSpace(request.UserId))
        {
            var decryptedUserId = _idEncryption.TryDecrypt(request.UserId.Trim());
            if (!decryptedUserId.HasValue || decryptedUserId.Value == Guid.Empty)
            {
                return this.ErrorResult(
                    Error.Validation(ErrorCodes.InvalidId, "Invalid user identifier.")
                );
            }
            userId = decryptedUserId.Value;
        }

        Guid? tenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId.Trim());
            if (!decryptedTenantId.HasValue || decryptedTenantId.Value == Guid.Empty)
            {
                return this.ErrorResult(
                    Error.Validation(ErrorCodes.InvalidId, "Invalid tenant identifier.")
                );
            }
            tenantId = decryptedTenantId.Value;
        }

        var result = await _mediator.Send(
            new SendNotificationCommand(
                request.Title,
                request.Body,
                request.Target,
                userId,
                tenantId,
                request.Type,
                request.Category,
                request.ActionUrl,
                request.MetadataJson
            )
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Marks a single notification as read for the current user.
    /// </summary>
    /// <param name="id">The encrypted notification identifier.</param>
    /// <returns>No content when marked as read.</returns>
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
    /// Marks all unread notifications as read for the current user.
    /// </summary>
    /// <returns>No content when all notifications are marked as read.</returns>
    [HttpPatch("read-all")]
    [PermissionRequired("notifications.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkAllAsRead()
    {
        var result = await _mediator.Send(new MarkAllAsReadCommand(_currentUser.Id!.Value));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Deletes a notification for the current user.
    /// </summary>
    /// <param name="id">The encrypted notification identifier.</param>
    /// <returns>No content when the notification is deleted.</returns>
    [HttpDelete("{id}")]
    [PermissionRequired("notifications.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeleteNotification(string id)
    {
        var result = await _mediator.Send(
            new DeleteNotificationCommand(id, _currentUser.Id!.Value)
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates notification preferences for the current user.
    /// </summary>
    /// <param name="request">The updated preference collection payload.</param>
    /// <returns>No content when preferences are updated.</returns>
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
