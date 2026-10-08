using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.ReorderAnswerOptions;

/// <summary>
/// Validator for ReorderAnswerOptionsCommand.
/// </summary>
public sealed class ReorderAnswerOptionsCommandValidator : AbstractValidator<ReorderAnswerOptionsCommand>
{
    public ReorderAnswerOptionsCommandValidator()
    {
            RuleFor(v => v.QuestionId).NotEmpty();
            RuleFor(v => v.OrderedOptionIds).NotEmpty();
    }
}
