using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using AstraFlow.Mediator;

namespace Core.Application.Features.Notification.Queries;


/// <summary>
/// Get notification preferences for a user.
/// </summary>
public sealed class GetPreferencesQueryHandler
    : IRequestHandler<GetPreferencesQuery, Result<IReadOnlyList<NotificationPreferenceResponse>>>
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
        CancellationToken cancellationToken
    )
    {
        var prefs = await _repo.GetByUserIdAsync(request.UserId, cancellationToken);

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
