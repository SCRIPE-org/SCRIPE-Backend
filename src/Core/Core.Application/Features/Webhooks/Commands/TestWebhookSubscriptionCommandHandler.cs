using System.Security.Cryptography;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Webhooks.Commands;

// ═══════════════════════════════════════════════════════════════
//  TEST PING
// ═══════════════════════════════════════════════════════════════

public sealed class TestWebhookSubscriptionCommandHandler
    : IRequestHandler<
        TestWebhookSubscriptionCommand,
        Result<Core.Application.Abstractions.WebhookTestResult>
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
        CancellationToken cancellationToken
    )
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null)
            return Result.Failure<Core.Application.Abstractions.WebhookTestResult>(
                Error.Validation("Webhook.InvalidId", "Invalid webhook ID.")
            );

        var sub = await _repo.GetByIdAsync(id.Value, cancellationToken);
        if (
            sub is null
            || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub)
        )
            return Result.Failure<Core.Application.Abstractions.WebhookTestResult>(
                Error.NotFound("Webhook.NotFound", _l.NotFound("webhook"))
            );

        var result = await _webhookService.TestAsync(sub.Id, cancellationToken);
        return Result.Success(result);
    }
}
