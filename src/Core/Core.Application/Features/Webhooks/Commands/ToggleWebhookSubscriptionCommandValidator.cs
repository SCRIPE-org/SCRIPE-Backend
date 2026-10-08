using FluentValidation;

namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Validator for ToggleWebhookSubscriptionCommandValidator.
/// </summary>
public sealed class ToggleWebhookSubscriptionCommandValidator : AbstractValidator<ToggleWebhookSubscriptionCommand>
{
    public ToggleWebhookSubscriptionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
