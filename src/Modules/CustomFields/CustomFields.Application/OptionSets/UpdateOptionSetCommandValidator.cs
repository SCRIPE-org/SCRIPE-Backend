using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for UpdateOptionSetCommand.
/// </summary>
public sealed class UpdateOptionSetCommandValidator : AbstractValidator<UpdateOptionSetCommand>
{
    public UpdateOptionSetCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).MaximumLength(200).When(v => v.LabelAr != null);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
    }
}
