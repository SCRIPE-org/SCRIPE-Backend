using FluentValidation;

namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Validator for CreateWebhookSubscriptionCommand.
/// </summary>
public sealed class CreateWebhookSubscriptionCommandValidator : AbstractValidator<CreateWebhookSubscriptionCommand>
{
    public CreateWebhookSubscriptionCommandValidator()
    {
            RuleFor(v => v.Url).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.Events).NotEmpty();
            RuleFor(v => v.Scope).NotEmpty().MaximumLength(200);
    }
}
