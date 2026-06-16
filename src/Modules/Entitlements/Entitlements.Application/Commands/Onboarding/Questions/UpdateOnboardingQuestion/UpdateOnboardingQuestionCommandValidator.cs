using FluentValidation;
using Entitlements.Application.Commands.Onboarding;

namespace Entitlements.Application.Commands.Onboarding.Questions.UpdateOnboardingQuestion;

/// <summary>
/// Validator for UpdateOnboardingQuestionCommand.
/// </summary>
public sealed class UpdateOnboardingQuestionCommandValidator
    : AbstractValidator<UpdateOnboardingQuestionCommand>
{
    public UpdateOnboardingQuestionCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();

        RuleFor(x => x.Key)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.LabelEn)
            .NotEmpty()
            .MaximumLength(500);

        RuleFor(x => x.LabelAr)
            .NotEmpty()
            .MaximumLength(500);

        RuleFor(x => x.QuestionType)
            .NotEmpty()
            .Must(t => t is "SingleSelect" or "MultiSelect")
            .WithMessage("QuestionType must be 'SingleSelect' or 'MultiSelect'.");

        RuleFor(x => x.MinSelections)
            .GreaterThan(0);

        RuleFor(x => x.MaxSelections)
            .GreaterThanOrEqualTo(x => x.MinSelections);

        RuleFor(x => x.HintEn)
            .MaximumLength(1000)
            .When(x => x.HintEn != null);

        RuleFor(x => x.HintAr)
            .MaximumLength(1000)
            .When(x => x.HintAr != null);

        RuleFor(x => x.IconKey)
            .MaximumLength(100)
            .When(x => x.IconKey != null);

        RuleFor(x => x.DependsOnQuestionKey)
            .MaximumLength(100)
            .When(x => x.DependsOnQuestionKey != null);

        RuleFor(x => x.DependsOnAnswerValue)
            .MaximumLength(200)
            .When(x => x.DependsOnAnswerValue != null);

        RuleFor(x => x.Options)
            .NotEmpty()
            .WithMessage("At least one answer option is required.");

        RuleForEach(x => x.Options).ChildRules(o =>
        {
            o.RuleFor(opt => opt.Value)
                .NotEmpty()
                .MaximumLength(200);

            o.RuleFor(opt => opt.LabelEn)
                .NotEmpty()
                .MaximumLength(500);

            o.RuleFor(opt => opt.LabelAr)
                .NotEmpty()
                .MaximumLength(500);

            o.RuleFor(opt => opt.SublabelEn)
                .MaximumLength(500)
                .When(opt => opt.SublabelEn != null);

            o.RuleFor(opt => opt.SublabelAr)
                .MaximumLength(500)
                .When(opt => opt.SublabelAr != null);

            o.RuleFor(opt => opt.IconKey)
                .MaximumLength(100)
                .When(opt => opt.IconKey != null);

            o.RuleFor(opt => opt.SignalWeight)
                .InclusiveBetween(
                    OnboardingOptionValidation.MinSignalWeight,
                    OnboardingOptionValidation.MaxSignalWeight);
        });
    }
}
