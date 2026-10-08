using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for DeleteOptionSetCommandValidator.
/// </summary>
public sealed class DeleteOptionSetCommandValidator : AbstractValidator<DeleteOptionSetCommand>
{
    public DeleteOptionSetCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
