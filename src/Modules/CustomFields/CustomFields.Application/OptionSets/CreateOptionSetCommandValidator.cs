using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for CreateOptionSetCommand.
/// </summary>
public sealed class CreateOptionSetCommandValidator : AbstractValidator<CreateOptionSetCommand>
{
    public CreateOptionSetCommandValidator()
    {
            RuleFor(v => v.StableKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).MaximumLength(200).When(v => v.LabelAr != null);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
    }
}
