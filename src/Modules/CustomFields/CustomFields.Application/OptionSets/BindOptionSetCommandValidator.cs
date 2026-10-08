using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for BindOptionSetCommandValidator.
/// </summary>
public sealed class BindOptionSetCommandValidator : AbstractValidator<BindOptionSetCommand>
{
    public BindOptionSetCommandValidator()
    {
            RuleFor(v => v.FieldVersionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.OptionSetVersionId).NotEmpty().MaximumLength(200);
        }
}
