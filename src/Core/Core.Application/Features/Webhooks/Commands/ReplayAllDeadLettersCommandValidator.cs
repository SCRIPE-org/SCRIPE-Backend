using FluentValidation;

namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Validator for ReplayAllDeadLettersCommand.
/// </summary>
public sealed class ReplayAllDeadLettersCommandValidator : AbstractValidator<ReplayAllDeadLettersCommand>
{
    public ReplayAllDeadLettersCommandValidator()
    {
            RuleFor(v => v.SubscriptionId).NotEmpty();
    }
}
