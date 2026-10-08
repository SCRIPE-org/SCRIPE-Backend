using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for UpdateOptionSetCommandValidator.
/// </summary>
public sealed class UpdateOptionSetCommandValidator : AbstractValidator<UpdateOptionSetCommand>
{
    public UpdateOptionSetCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.null).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
