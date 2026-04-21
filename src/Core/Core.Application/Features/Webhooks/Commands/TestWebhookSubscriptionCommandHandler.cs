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
//  TEST PING
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class TestWebhookSubscriptionCommandHandler
    : ICommandHandler<
        TestWebhookSubscriptionCommand,
        Core.Application.Abstractions.WebhookTestResult
    >
{
    private readonly IWebhookService _webhookService;
    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public TestWebhookSubscriptionCommandHandler(
        IWebhookService webhookService,
        IWebhookRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _webhookService = webhookService;
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<Core.Application.Abstractions.WebhookTestResult>> Handle(
        TestWebhookSubscriptionCommand request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null)
            return Result.Failure<Core.Application.Abstractions.WebhookTestResult>(
                new Error("Webhook.InvalidId", "Invalid webhook ID.")
            );

        var sub = await _repo.GetByIdAsync(id.Value, ct);
        if (sub is null || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub))
            return Result.Failure<Core.Application.Abstractions.WebhookTestResult>(
                new Error("Webhook.NotFound", _l.NotFound("webhook"))
            );

        var result = await _webhookService.TestAsync(sub.Id, ct);
        return Result.Success(result);
    }
}
