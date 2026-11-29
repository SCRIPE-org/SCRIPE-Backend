using Core.Application.Abstractions;

namespace Integrations.Application;

/// <summary>
/// Registers Integrations' two entity types. Ships its own catalog per the pattern
/// CoreEntityTypeCatalog.cs documents for modules beyond the foundational three
/// (OrganizationCore/PartyKernel/Hrms). WebhookSubscription's entity class physically lives
/// in Core.Domain (shared infrastructure entity), but Integrations owns its controller
/// (WebhooksController), its permission resource ("webhooks"), and its repository
/// implementation (WebhookRepository, in this module's own Infrastructure layer) -- so it is
/// registered here, by owning module, not by C# namespace.
/// </summary>
public sealed class IntegrationsEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register(
            "integrations.api-key",
            "Integrations",
            "API Key",
            "مفتاح واجهة برمجة التطبيقات",
            "apikeys"
        );
        registry.Register(
            "integrations.webhook-subscription",
            "Integrations",
            "Webhook Subscription",
            "اشتراك الويب هوك",
            "webhooks"
        );
    }
}
