using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for CreateCustomFieldCommand.
/// </summary>
public sealed class CreateCustomFieldCommandValidator : AbstractValidator<CreateCustomFieldCommand>
{
    public CreateCustomFieldCommandValidator()
    {
            RuleFor(v => v.EntityTypeKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).MaximumLength(200).When(v => v.LabelAr != null);
            RuleFor(v => v.PlaceholderEn).MaximumLength(200).When(v => v.PlaceholderEn != null);
            RuleFor(v => v.PlaceholderAr).MaximumLength(200).When(v => v.PlaceholderAr != null);
            RuleFor(v => v.Options).MaximumLength(200).When(v => v.Options != null);
    }
}
