using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for CreateContactCommand.
/// </summary>
public sealed class CreateContactCommandValidator : AbstractValidator<CreateContactCommand>
{
    public CreateContactCommandValidator()
    {
        RuleFor(v => v.Type).IsInEnum();
        RuleFor(v => v.DisplayName).NotEmpty().MaximumLength(200);
        RuleFor(v => v.IdempotencyKey).MaximumLength(200);
    }
}
