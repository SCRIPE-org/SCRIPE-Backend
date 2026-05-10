using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Core.Application.Features.Notification.Queries;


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
