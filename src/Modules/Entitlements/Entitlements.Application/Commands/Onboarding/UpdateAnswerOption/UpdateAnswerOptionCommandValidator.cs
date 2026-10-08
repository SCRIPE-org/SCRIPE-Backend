using Entitlements.Application.Commands.Onboarding;
using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.UpdateAnswerOption;

/// <summary>
/// Defines utility methods and parameters for the Update Answer Option Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class UpdateAnswerOptionCommandValidator : AbstractValidator<UpdateAnswerOptionCommand>
{
    public UpdateAnswerOptionCommandValidator()
    {
            RuleFor(v => v.QuestionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.OptionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Value).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SublabelEn).MaximumLength(200);
            RuleFor(v => v.SublabelAr).MaximumLength(200);
            RuleFor(v => v.IconKey).MaximumLength(200);
            RuleFor(v => v.SignalWeight).NotEmpty();
            RuleFor(v => v.RelevanceBoost).NotEmpty();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
