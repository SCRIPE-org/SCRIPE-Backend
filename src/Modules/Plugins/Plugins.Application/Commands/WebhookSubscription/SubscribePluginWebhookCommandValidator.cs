using FluentValidation;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>
/// Validator for SubscribePluginWebhookCommandValidator.
/// </summary>
public sealed class SubscribePluginWebhookCommandValidator : AbstractValidator<SubscribePluginWebhookCommand>
{
    public SubscribePluginWebhookCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.EventType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CallbackUrl).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CallerInstallationId).NotEmpty();
        }
}
