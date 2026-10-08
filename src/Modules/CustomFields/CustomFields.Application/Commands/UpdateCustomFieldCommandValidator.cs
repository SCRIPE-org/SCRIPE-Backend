using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for UpdateCustomFieldCommand.
/// </summary>
public sealed class UpdateCustomFieldCommandValidator : AbstractValidator<UpdateCustomFieldCommand>
{
    public UpdateCustomFieldCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).MaximumLength(200).When(v => v.LabelAr != null);
            RuleFor(v => v.PlaceholderEn).MaximumLength(200).When(v => v.PlaceholderEn != null);
            RuleFor(v => v.PlaceholderAr).MaximumLength(200).When(v => v.PlaceholderAr != null);
            RuleFor(v => v.Options).MaximumLength(200).When(v => v.Options != null);
            RuleFor(v => v.ValidatorParam).MaximumLength(200).When(v => v.ValidatorParam != null);
    }
}
