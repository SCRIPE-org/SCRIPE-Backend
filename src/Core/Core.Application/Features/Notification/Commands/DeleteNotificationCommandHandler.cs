using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Delete a notification.
/// </summary>
public sealed class DeleteNotificationCommandHandler
    : IRequestHandler<DeleteNotificationCommand, Result>
{
    private readonly INotificationRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public DeleteNotificationCommandHandler(
        INotificationRepository repo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result> Handle(
        DeleteNotificationCommand request,
        CancellationToken cancellationToken
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.NotificationId);
        if (decryptedId is null)
            return Result.Failure(
                Error.Validation("Notification.InvalidId", "Invalid notification ID.")
            );

        var deleted = await _repo.DeleteAsync(decryptedId.Value, request.UserId, cancellationToken);
        if (!deleted)
            return Result.Failure(
                Error.NotFound("Notification.NotFound", _l.NotFound("notification"))
            );

        return Result.Success();
    }
}
