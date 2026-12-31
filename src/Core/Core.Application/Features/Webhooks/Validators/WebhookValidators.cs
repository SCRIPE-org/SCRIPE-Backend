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
        RuleFor(v => v.Description).MaximumLength(500).When(v => v.Description != null);
        RuleFor(v => v.Events)
            .NotNull()
            .NotEmpty()
            .Must(events =>
                events.Length <= 50
                && events.All(e => !string.IsNullOrWhiteSpace(e) && e.Trim().Length <= 200)
            )
            .WithMessage("Between 1 and 50 non-empty webhook event types are required.");
        RuleFor(v => v.Scope)
            .NotEmpty()
            .Must(scope => CreateWebhookSubscriptionCommandHandler.TryParseScope(scope, out _))
            .WithMessage(
                "Webhook scope must be tenant_only, tenant_with_children, platform_only, or all_tenants."
            );
        RuleFor(v => v.MaxRetries).InclusiveBetween(0, 10);
        RuleFor(v => v.MaxConsecutiveFailures).InclusiveBetween(0, 100);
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
        RuleFor(v => v.Description).MaximumLength(500).When(v => v.Description != null);
        RuleFor(v => v.Events)
            .Must(events =>
                events is { Length: > 0 and <= 50 }
                && events.All(e => !string.IsNullOrWhiteSpace(e) && e.Trim().Length <= 200)
            )
            .WithMessage("Between 1 and 50 non-empty webhook event types are required.")
            .When(v => v.Events != null);
        RuleFor(v => v.Scope)
            .Must(scope => CreateWebhookSubscriptionCommandHandler.TryParseScope(scope, out _))
            .WithMessage(
                "Webhook scope must be tenant_only, tenant_with_children, platform_only, or all_tenants."
            )
            .When(v => v.Scope != null);
        RuleFor(v => v.MaxRetries)
            .InclusiveBetween(0, 10)
            .When(v => v.MaxRetries.HasValue);
        RuleFor(v => v.MaxConsecutiveFailures)
            .InclusiveBetween(0, 100)
            .When(v => v.MaxConsecutiveFailures.HasValue);
    }
}
