using Core.Application.Features.Webhooks;
using FluentValidation;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>
/// Validator for SubscribePluginWebhookCommand.
/// </summary>
public sealed class SubscribePluginWebhookCommandValidator
    : AbstractValidator<SubscribePluginWebhookCommand>
{
    public SubscribePluginWebhookCommandValidator()
    {
        RuleFor(v => v.InstallationId).NotEmpty();
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.EventType).NotEmpty().MaximumLength(200);
        RuleFor(v => v.CallbackUrl)
            .NotEmpty()
            .MaximumLength(2048)
            .Must(url => WebhookUrlPolicy.IsStructurallyValid(url))
            .WithMessage(
                "Webhook callback URL must be a valid HTTPS URL (localhost and loopback addresses are not allowed)."
            );
        RuleFor(v => v.CallerInstallationId).NotEmpty();
    }
}
