using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for RebindOptionSetCommand.
/// </summary>
public sealed class RebindOptionSetCommandValidator : AbstractValidator<RebindOptionSetCommand>
{
    public RebindOptionSetCommandValidator()
    {
            RuleFor(v => v.FieldVersionId).NotEmpty();
            RuleFor(v => v.OptionSetVersionId).NotEmpty();
    }
}
