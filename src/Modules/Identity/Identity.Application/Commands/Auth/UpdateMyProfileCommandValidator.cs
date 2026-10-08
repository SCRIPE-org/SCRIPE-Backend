using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for UpdateMyProfileCommandValidator.
/// </summary>
public sealed class UpdateMyProfileCommandValidator : AbstractValidator<UpdateMyProfileCommand>
{
    public UpdateMyProfileCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
            RuleFor(v => v.FirstName).MaximumLength(200);
            RuleFor(v => v.LastName).MaximumLength(200);
            RuleFor(v => v.PhoneNumber).MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
