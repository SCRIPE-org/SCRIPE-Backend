using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for UnbindOptionSetCommand.
/// </summary>
public sealed class UnbindOptionSetCommandValidator : AbstractValidator<UnbindOptionSetCommand>
{
    public UnbindOptionSetCommandValidator()
    {
            RuleFor(v => v.FieldVersionId).NotEmpty();
    }
}
