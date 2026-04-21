using System.Security.Cryptography;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Webhooks.Commands;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  UPDATE
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class UpdateWebhookSubscriptionCommandHandler
    : ICommandHandler<UpdateWebhookSubscriptionCommand>
{
    private readonly IWebhookRepository _repo;
    private readonly IUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public UpdateWebhookSubscriptionCommandHandler(
        IWebhookRepository repo,
        IUnitOfWork uow,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _uow = uow;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateWebhookSubscriptionCommand request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null)
            return Result.Failure(new Error("Webhook.InvalidId", "Invalid webhook ID."));

        var sub = await _repo.GetByIdAsync(id.Value, ct);
        if (sub is null || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub))
            return Result.Failure(new Error("Webhook.NotFound", _l.NotFound("webhook")));

        if (request.Url is not null)
            sub.Url = request.Url.Trim();
        if (request.Description is not null)
            sub.Description = request.Description.Trim();
        if (request.Events is not null)
            sub.Events = request.Events;
        if (request.MaxRetries.HasValue)
            sub.MaxRetries = request.MaxRetries.Value;
        if (request.MaxConsecutiveFailures.HasValue)
            sub.MaxConsecutiveFailures = request.MaxConsecutiveFailures.Value;
        if (request.IncludeChildren.HasValue)
            sub.IncludeChildren = request.IncludeChildren.Value;

        await _repo.UpdateAsync(sub, ct);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
