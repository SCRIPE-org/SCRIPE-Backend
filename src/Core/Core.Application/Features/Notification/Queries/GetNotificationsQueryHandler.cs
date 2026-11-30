using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;

namespace Core.Application.Features.Notification.Queries;

/// <summary>
/// Get paginated notifications for a user.
/// </summary>
public sealed class GetNotificationsQueryHandler
    : IRequestHandler<GetNotificationsQuery, Result<NotificationListResponse>>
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
        CancellationToken cancellationToken
    )
    {
        var (items, totalCount) = await _repo.GetByUserIdAsync(
            request.UserId,
            request.Page,
            request.PageSize,
            request.IsRead,
            request.Category,
            cancellationToken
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
                n.CreatedAt,
                n.TitleEn,
                n.TitleAr,
                n.BodyEn,
                n.BodyAr
            ))
            .ToList();

        return Result.Success<NotificationListResponse>(
            new NotificationListResponse(dtos, totalCount, request.Page, request.PageSize)
        );
    }
}
