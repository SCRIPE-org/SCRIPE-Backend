using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Messaging;

namespace Core.Application.Features.Notification.Queries;

/// <summary>
/// Get paginated notifications for a user.
/// </summary>
public sealed class GetNotificationsQueryHandler
    : IQueryHandler<GetNotificationsQuery, NotificationListResponse>
{
    private readonly INotificationRepository _repo;
    private readonly IIdEncryptionService _idEncryption;

    public GetNotificationsQueryHandler(
        INotificationRepository repo,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<NotificationListResponse>> Handle(
        GetNotificationsQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = await _repo.GetByUserIdAsync(
            request.UserId,
            request.Page,
            request.PageSize,
            request.IsRead,
            request.Category,
            ct
        );

        var dtos = items
            .Select(n => new NotificationResponse(
                _idEncryption.Encrypt(n.Id),
                n.Title,
                n.Body,
                n.Type.ToString(),
                n.Category.ToString(),
                n.IsRead,
                n.ReadAt,
                n.ActionUrl,
                n.MetadataJson,
                n.CreatedAt
            ))
            .ToList();

        return Result.Success<NotificationListResponse>(
            new NotificationListResponse(dtos, totalCount, request.Page, request.PageSize)
        );
    }
}

/// <summary>
/// Get unread count for the bell badge.
/// </summary>
public sealed class GetUnreadCountQueryHandler
    : IQueryHandler<GetUnreadCountQuery, UnreadCountResponse>
{
    private readonly INotificationRepository _repo;

    public GetUnreadCountQueryHandler(INotificationRepository repo) => _repo = repo;

    public async Task<Result<UnreadCountResponse>> Handle(
        GetUnreadCountQuery request,
        CancellationToken ct
    )
    {
        var count = await _repo.GetUnreadCountAsync(request.UserId, ct);
        return Result.Success<UnreadCountResponse>(new UnreadCountResponse(count));
    }
}

/// <summary>
/// Get notification preferences for a user.
/// </summary>
public sealed class GetPreferencesQueryHandler
    : IQueryHandler<GetPreferencesQuery, IReadOnlyList<NotificationPreferenceResponse>>
{
    private readonly INotificationPreferenceRepository _repo;
    private readonly IIdEncryptionService _idEncryption;

    public GetPreferencesQueryHandler(
        INotificationPreferenceRepository repo,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<NotificationPreferenceResponse>>> Handle(
        GetPreferencesQuery request,
        CancellationToken ct
    )
    {
        var prefs = await _repo.GetByUserIdAsync(request.UserId, ct);

        var dtos = prefs
            .Select(p => new NotificationPreferenceResponse(
                _idEncryption.Encrypt(p.Id),
                p.Channel.ToString(),
                p.Category.ToString(),
                p.Enabled,
                p.QuietHoursStart,
                p.QuietHoursEnd
            ))
            .ToList();

        return Result.Success<IReadOnlyList<NotificationPreferenceResponse>>(dtos);
    }
}
