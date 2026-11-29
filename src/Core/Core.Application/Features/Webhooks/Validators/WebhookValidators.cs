using Core.Application.Features.Webhooks.Commands;
using FluentValidation;

namespace Core.Application.Features.Webhooks.Validators;

public sealed class CreateWebhookSubscriptionCommandValidator
    : AbstractValidator<CreateWebhookSubscriptionCommand>
{
    public CreateWebhookSubscriptionCommandValidator()
    {
        RuleFor(v => v.Url)
            .NotEmpty()
            .MaximumLength(2048)
            .Must(url => WebhookUrlPolicy.IsStructurallyValid(url))
            .WithMessage(
                "Webhook URL must be a valid HTTPS URL (localhost and loopback addresses are not allowed)."
            );
        RuleFor(v => v.Events).NotNull().NotEmpty();
    }
}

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
    }
}
