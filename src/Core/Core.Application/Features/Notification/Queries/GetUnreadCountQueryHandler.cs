using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using AstraFlow.Mediator;

namespace Core.Application.Features.Notification.Queries;


/// <summary>
/// Get unread count for the bell badge.
/// </summary>
public sealed class GetUnreadCountQueryHandler
    : IRequestHandler<GetUnreadCountQuery, Result<UnreadCountResponse>>
{
    private readonly INotificationRepository _repo;

    public GetUnreadCountQueryHandler(INotificationRepository repo) => _repo = repo;

    public async Task<Result<UnreadCountResponse>> Handle(
        GetUnreadCountQuery request,
        CancellationToken cancellationToken
    )
    {
        var count = await _repo.GetUnreadCountAsync(request.UserId, cancellationToken);
        return Result.Success<UnreadCountResponse>(new UnreadCountResponse(count));
    }
}
