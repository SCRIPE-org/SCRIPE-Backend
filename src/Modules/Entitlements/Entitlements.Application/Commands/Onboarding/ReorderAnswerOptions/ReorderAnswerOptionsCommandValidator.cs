using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.ReorderAnswerOptions;

/// <summary>
/// Defines utility methods and parameters for the Reorder Answer Options Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class ReorderAnswerOptionsCommandValidator : AbstractValidator<ReorderAnswerOptionsCommand>
{
    public ReorderAnswerOptionsCommandValidator()
    {
            RuleFor(v => v.QuestionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.OrderedOptionIds).NotNull();
        }
}
