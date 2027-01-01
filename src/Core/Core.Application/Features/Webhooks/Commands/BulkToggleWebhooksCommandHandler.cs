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

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  BULK TOGGLE
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the BulkToggleWebhooksCommandHandler type.
/// </summary>
public sealed class BulkToggleWebhooksCommandHandler
    : IRequestHandler<BulkToggleWebhooksCommand, Result>
{
    private readonly IWebhookRepository _repo;
    private readonly IWebhookUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<BulkToggleWebhooksCommandHandler> _logger;

    public BulkToggleWebhooksCommandHandler(
        IWebhookRepository repo,
        IWebhookUnitOfWork uow,
        ICurrentUser currentUser,
        ILogger<BulkToggleWebhooksCommandHandler> logger
    )
    {
        _repo = repo;
        _uow = uow;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result> Handle(
        BulkToggleWebhooksCommand request,
        CancellationToken cancellationToken
    )
    {
        Guid? resolvedTenantId = CreateWebhookSubscriptionCommandHandler.ResolveEffectiveTenantId(
            _currentUser
        );
        if (!_currentUser.IsSystemProtectedUser && !resolvedTenantId.HasValue)
            return Result.Failure(
                Error.Forbidden(
                    "Webhook.Unauthorized",
                    "You must be a system protected user or belong to a tenant to bulk-toggle webhooks."
                )
            );

        // Scope: Un-drilled System Protected User toggles all, drilled/tenant user toggles only their tenant
        Guid? scopeTenantId =
            _currentUser.IsSystemProtectedUser && !resolvedTenantId.HasValue
                ? null
                : resolvedTenantId;

        var subscriptions = await _repo.GetAllByTenantAsync(scopeTenantId, cancellationToken);

        foreach (var sub in subscriptions)
        {
            sub.IsActive = request.IsActive;
            if (request.IsActive)
            {
                sub.ConsecutiveFailures = 0;
                sub.LastDeliveryStatus = null;
            }
            await _repo.UpdateAsync(sub, cancellationToken);
        }

        await _uow.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Bulk toggled {Count} webhooks to {Status} (scope: {Scope})",
            subscriptions.Count,
            request.IsActive ? "Active" : "Inactive",
            scopeTenantId?.ToString() ?? "system"
        );

        return Result.Success();
    }
}
