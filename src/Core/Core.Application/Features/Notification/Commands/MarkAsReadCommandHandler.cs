using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Notification.Commands;

/// <summary>
/// Mark a single notification as read.
/// </summary>
public sealed class MarkAsReadCommandHandler : IRequestHandler<MarkAsReadCommand, Result>
{
    private readonly INotificationRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public MarkAsReadCommandHandler(
        INotificationRepository repo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result> Handle(MarkAsReadCommand request, CancellationToken cancellationToken)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.NotificationId);
        if (decryptedId is null)
            return Result.Failure(
                Error.Validation("Notification.InvalidId", "Invalid notification ID.")
            );

        var success = await _repo.MarkAsReadAsync(
            decryptedId.Value,
            request.UserId,
            cancellationToken
        );
        return success
            ? Result.Success()
            : Result.Failure(Error.NotFound("Notification.NotFound", _l.NotFound("notification")));
    }
}
