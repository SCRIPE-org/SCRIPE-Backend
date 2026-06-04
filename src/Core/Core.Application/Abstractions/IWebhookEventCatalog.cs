namespace Core.Application.Abstractions;

/// <summary>
/// Interface for module webhook event catalog self-registration.
/// Each module implements this to declare its owned webhook event types.
/// Registration is called once during application startup (post-build),
/// following the same auto-discovery pattern as <see cref="Core.Infrastructure.Architecture.IModuleRegistration"/>.
/// </summary>
public interface IWebhookEventCatalog
{
    /// <summary>
    /// Register this module's webhook event types into the shared registry.
    /// </summary>
    void Register(IWebhookEventRegistry registry);
}
