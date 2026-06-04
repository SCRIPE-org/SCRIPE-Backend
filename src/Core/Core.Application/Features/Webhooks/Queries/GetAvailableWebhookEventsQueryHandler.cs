using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Webhooks.Queries;


// ═══════════════════════════════════════════════════════════════
//  AVAILABLE EVENT TYPES (with billing events)
// ═══════════════════════════════════════════════════════════════

public sealed class GetAvailableWebhookEventsQueryHandler
    : IRequestHandler<GetAvailableWebhookEventsQuery, Result<IReadOnlyList<WebhookEventTypeItem>>>
{
    private readonly IWebhookEventRegistry _registry;

    public GetAvailableWebhookEventsQueryHandler(IWebhookEventRegistry registry)
    {
        _registry = registry;
    }

    public Task<Result<IReadOnlyList<WebhookEventTypeItem>>> Handle(
        GetAvailableWebhookEventsQuery request,
        CancellationToken cancellationToken
    )
    {
        return Task.FromResult(Result.Success(_registry.GetAll()));
    }
}
