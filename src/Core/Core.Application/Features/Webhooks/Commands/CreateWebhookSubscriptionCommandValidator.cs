using FluentValidation;

namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Validator for CreateWebhookSubscriptionCommandValidator.
/// </summary>
public sealed class CreateWebhookSubscriptionCommandValidator : AbstractValidator<CreateWebhookSubscriptionCommand>
{
    public CreateWebhookSubscriptionCommandValidator()
    {
            RuleFor(v => v.Url).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.Events).NotEmpty().MaximumLength(200);
            RuleFor(v => v."tenant_only").NotNull();
            RuleFor(v => v.3).NotNull();
            RuleFor(v => v.10).NotNull();
        }
}
