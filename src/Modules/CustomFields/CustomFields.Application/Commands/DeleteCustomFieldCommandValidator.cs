using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for DeleteCustomFieldCommandValidator.
/// </summary>
public sealed class DeleteCustomFieldCommandValidator : AbstractValidator<DeleteCustomFieldCommand>
{
    public DeleteCustomFieldCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.false).NotNull();
        }
}
