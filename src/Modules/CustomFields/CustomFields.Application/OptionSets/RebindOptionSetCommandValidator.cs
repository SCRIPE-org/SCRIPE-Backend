using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for RebindOptionSetCommandValidator.
/// </summary>
public sealed class RebindOptionSetCommandValidator : AbstractValidator<RebindOptionSetCommand>
{
    public RebindOptionSetCommandValidator()
    {
            RuleFor(v => v.FieldVersionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.OptionSetVersionId).NotEmpty().MaximumLength(200);
        }
}
