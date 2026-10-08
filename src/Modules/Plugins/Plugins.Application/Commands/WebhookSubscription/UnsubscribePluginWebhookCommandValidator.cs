using FluentValidation;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>
/// Validator for UnsubscribePluginWebhookCommandValidator.
/// </summary>
public sealed class UnsubscribePluginWebhookCommandValidator : AbstractValidator<UnsubscribePluginWebhookCommand>
{
    public UnsubscribePluginWebhookCommandValidator()
    {
            RuleFor(v => v.SubscriptionId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.CallerInstallationId).NotEmpty();
        }
}
