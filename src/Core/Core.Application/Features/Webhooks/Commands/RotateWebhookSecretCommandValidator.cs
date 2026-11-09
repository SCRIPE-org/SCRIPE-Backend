using FluentValidation;

namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Validator for RotateWebhookSecretCommand.
/// </summary>
public sealed class RotateWebhookSecretCommandValidator
    : AbstractValidator<RotateWebhookSecretCommand>
{
    public RotateWebhookSecretCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
