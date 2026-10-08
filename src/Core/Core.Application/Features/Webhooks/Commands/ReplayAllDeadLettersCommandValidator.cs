using FluentValidation;

namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Validator for ReplayAllDeadLettersCommandValidator.
/// </summary>
public sealed class ReplayAllDeadLettersCommandValidator : AbstractValidator<ReplayAllDeadLettersCommand>
{
    public ReplayAllDeadLettersCommandValidator()
    {
            RuleFor(v => v.SubscriptionId).NotEmpty().MaximumLength(200);
        }
}
