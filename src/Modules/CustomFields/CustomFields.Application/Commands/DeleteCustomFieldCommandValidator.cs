using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for DeleteCustomFieldCommand.
/// </summary>
public sealed class DeleteCustomFieldCommandValidator : AbstractValidator<DeleteCustomFieldCommand>
{
    public DeleteCustomFieldCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
