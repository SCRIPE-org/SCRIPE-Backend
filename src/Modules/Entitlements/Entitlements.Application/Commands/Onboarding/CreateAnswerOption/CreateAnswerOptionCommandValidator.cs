using Entitlements.Application.Commands.Onboarding;
using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.CreateAnswerOption;

/// <summary>
/// Validator for CreateAnswerOptionCommand.
/// </summary>
public sealed class CreateAnswerOptionCommandValidator : AbstractValidator<CreateAnswerOptionCommand>
{
    public CreateAnswerOptionCommandValidator()
    {
            RuleFor(v => v.QuestionId).NotEmpty();
            RuleFor(v => v.Value).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SublabelEn).MaximumLength(200).When(v => v.SublabelEn != null);
            RuleFor(v => v.SublabelAr).MaximumLength(200).When(v => v.SublabelAr != null);
            RuleFor(v => v.IconKey).MaximumLength(200).When(v => v.IconKey != null);
    }
}
