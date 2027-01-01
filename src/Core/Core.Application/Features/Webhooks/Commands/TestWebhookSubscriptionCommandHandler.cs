using System.Security.Cryptography;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Localization;
using Core.Application.Services;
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
    private readonly IWebhookEventRegistry? _eventRegistry;

    public TestWebhookSubscriptionCommandHandler(
        IWebhookService webhookService,
        IWebhookRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IWebhookEventRegistry? eventRegistry = null
    )
    {
        _webhookService = webhookService;
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _eventRegistry = eventRegistry;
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

        if (string.IsNullOrWhiteSpace(request.EventType))
        {
            var pingResult = await _webhookService.TestAsync(sub.Id, cancellationToken);
            return Result.Success(pingResult);
        }

        var requestedEventType = request.EventType.Trim();
        var catalogItem = _eventRegistry
            ?.GetAll()
            .FirstOrDefault(e =>
                string.Equals(e.Key, requestedEventType, StringComparison.OrdinalIgnoreCase)
            );
        if (catalogItem is null)
        {
            return Result.Failure<Core.Application.Abstractions.WebhookTestResult>(
                Error.Validation(
                    "Webhook.InvalidEventType",
                    "Event type is not registered in the webhook event catalog."
                )
            );
        }

        var samplePayload = WebhookSamplePayloadCatalog.GetForEvent(
            catalogItem.Key,
            catalogItem.Category
        );
        var sampleResult = await _webhookService.TestAsync(
            sub.Id,
            catalogItem.Key,
            samplePayload,
            cancellationToken
        );
        return Result.Success(sampleResult);
    }
}
