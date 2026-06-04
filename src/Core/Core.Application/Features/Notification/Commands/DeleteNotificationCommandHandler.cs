using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Notification.Commands;


/// <summary>
/// Delete a notification.
/// </summary>
public sealed class DeleteNotificationCommandHandler : IRequestHandler<DeleteNotificationCommand, Result>
{
    private readonly INotificationRepository _repo;
    private readonly IIdEncryptionService _idEncryption;

    public DeleteNotificationCommandHandler(
        INotificationRepository repo,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(DeleteNotificationCommand request, CancellationToken cancellationToken)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.NotificationId);
        if (decryptedId is null)
            return Result.Failure(new Error("Notification.InvalidId", "Invalid notification ID."));

        await _repo.DeleteAsync(decryptedId.Value, cancellationToken);
        return Result.Success();
    }
}
