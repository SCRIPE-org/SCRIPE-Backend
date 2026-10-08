using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for BindOptionSetCommand.
/// </summary>
public sealed class BindOptionSetCommandValidator : AbstractValidator<BindOptionSetCommand>
{
    public BindOptionSetCommandValidator()
    {
            RuleFor(v => v.FieldVersionId).NotEmpty();
            RuleFor(v => v.OptionSetVersionId).NotEmpty();
    }
}
