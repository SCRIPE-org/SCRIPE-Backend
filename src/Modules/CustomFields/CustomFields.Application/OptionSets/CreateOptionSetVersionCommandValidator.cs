using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for CreateOptionSetVersionCommandValidator.
/// </summary>
public sealed class CreateOptionSetVersionCommandValidator : AbstractValidator<CreateOptionSetVersionCommand>
{
    public CreateOptionSetVersionCommandValidator()
    {
            RuleFor(v => v.OptionSetId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Items).NotNull();
        }
}
