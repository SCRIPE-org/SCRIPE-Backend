using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.ReorderAnswerOptions;

/// <summary>
/// Defines utility methods and parameters for the Reorder Answer Options Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class ReorderAnswerOptionsCommandValidator : AbstractValidator<ReorderAnswerOptionsCommand>
{
    public ReorderAnswerOptionsCommandValidator()
    {
        RuleFor(x => x.QuestionId).NotEmpty();
        RuleFor(x => x.OrderedOptionIds)
            .NotEmpty()
            .Must(ids => ids.Distinct(StringComparer.Ordinal).Count() == ids.Count)
            .WithMessage("Option order cannot contain duplicate IDs.");
    }
}
