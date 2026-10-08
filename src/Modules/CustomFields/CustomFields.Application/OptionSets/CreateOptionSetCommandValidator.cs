using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for CreateOptionSetCommandValidator.
/// </summary>
public sealed class CreateOptionSetCommandValidator : AbstractValidator<CreateOptionSetCommand>
{
    public CreateOptionSetCommandValidator()
    {
            RuleFor(v => v.StableKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.false).NotNull();
        }
}
