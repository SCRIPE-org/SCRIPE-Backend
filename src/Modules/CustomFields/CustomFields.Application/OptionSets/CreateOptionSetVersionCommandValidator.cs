using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for CreateOptionSetVersionCommand.
/// </summary>
public sealed class CreateOptionSetVersionCommandValidator : AbstractValidator<CreateOptionSetVersionCommand>
{
    public CreateOptionSetVersionCommandValidator()
    {
            RuleFor(v => v.OptionSetId).NotEmpty();
            RuleFor(v => v.Items).NotNull();
    }
}
