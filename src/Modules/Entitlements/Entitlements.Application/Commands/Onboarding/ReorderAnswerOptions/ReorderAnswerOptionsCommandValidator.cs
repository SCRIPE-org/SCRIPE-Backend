using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.ReorderAnswerOptions;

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
