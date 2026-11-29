using FluentValidation;

namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Validator for UpdateWebhookSubscriptionCommand.
/// </summary>
public sealed class UpdateWebhookSubscriptionCommandValidator
    : AbstractValidator<UpdateWebhookSubscriptionCommand>
{
    public UpdateWebhookSubscriptionCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Url)
            .MaximumLength(2048)
            .Must(url => WebhookUrlPolicy.IsStructurallyValid(url))
            .WithMessage(
                "Webhook URL must be a valid HTTPS URL (localhost and loopback addresses are not allowed)."
            )
            .When(v => v.Url != null);
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
        RuleFor(v => v.Events).NotEmpty().When(v => v.Events != null);
        RuleFor(v => v.Scope).MaximumLength(200).When(v => v.Scope != null);
    }
}
