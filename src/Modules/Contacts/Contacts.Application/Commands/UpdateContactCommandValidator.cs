using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for UpdateContactCommand.
/// </summary>
public sealed class UpdateContactCommandValidator : AbstractValidator<UpdateContactCommand>
{
    public UpdateContactCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.DisplayName).NotEmpty().MaximumLength(200);
    }
}
