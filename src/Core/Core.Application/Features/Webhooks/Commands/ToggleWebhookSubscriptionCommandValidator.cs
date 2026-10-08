using FluentValidation;

namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Validator for ToggleWebhookSubscriptionCommand.
/// </summary>
public sealed class ToggleWebhookSubscriptionCommandValidator : AbstractValidator<ToggleWebhookSubscriptionCommand>
{
    public ToggleWebhookSubscriptionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
