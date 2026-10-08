using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for UpdateUserCommandValidator.
/// </summary>
public sealed class UpdateUserCommandValidator : AbstractValidator<UpdateUserCommand>
{
    public UpdateUserCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.FirstName).MaximumLength(200);
            RuleFor(v => v.LastName).MaximumLength(200);
            RuleFor(v => v.MiddleName).MaximumLength(200);
            RuleFor(v => v.Country).MaximumLength(200);
            RuleFor(v => v.Government).MaximumLength(200);
            RuleFor(v => v.City).MaximumLength(200);
            RuleFor(v => v.Notes).MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
