using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for DeleteFieldGroupCommand.
/// </summary>
public sealed class DeleteFieldGroupCommandValidator : AbstractValidator<DeleteFieldGroupCommand>
{
    public DeleteFieldGroupCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
