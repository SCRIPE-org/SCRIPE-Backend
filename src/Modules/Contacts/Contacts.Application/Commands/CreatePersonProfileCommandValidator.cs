using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for CreatePersonProfileCommand.
/// </summary>
public sealed class CreatePersonProfileCommandValidator
    : AbstractValidator<CreatePersonProfileCommand>
{
    public CreatePersonProfileCommandValidator()
    {
        RuleFor(v => v.ContactId).NotEmpty();
        RuleFor(v => v.FirstName).NotEmpty().MaximumLength(200);
        RuleFor(v => v.LastName).NotEmpty().MaximumLength(200);
    }
}
