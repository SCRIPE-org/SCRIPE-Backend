using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for DeleteContactCommand.
/// </summary>
public sealed class DeleteContactCommandValidator : AbstractValidator<DeleteContactCommand>
{
    public DeleteContactCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
