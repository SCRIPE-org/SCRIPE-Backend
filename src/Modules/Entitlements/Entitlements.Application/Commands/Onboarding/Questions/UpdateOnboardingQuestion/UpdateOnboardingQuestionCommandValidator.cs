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
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EditionCategoryId).MaximumLength(200);
            RuleFor(v => v.QuestionType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.MinSelections).NotEmpty();
            RuleFor(v => v.MaxSelections).NotEmpty();
            RuleFor(v => v.IsRequired).NotNull();
            RuleFor(v => v.SortOrder).NotEmpty();
            RuleFor(v => v.DependsOnQuestionKey).MaximumLength(200);
            RuleFor(v => v.DependsOnAnswerValue).MaximumLength(200);
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.HintEn).MaximumLength(200);
            RuleFor(v => v.HintAr).MaximumLength(200);
            RuleFor(v => v.IconKey).MaximumLength(200);
            RuleFor(v => v.Options).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        });
    }
}
