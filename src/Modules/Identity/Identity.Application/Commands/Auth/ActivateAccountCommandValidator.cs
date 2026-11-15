using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for ActivateAccountCommand.
/// </summary>
public sealed class ActivateAccountCommandValidator : AbstractValidator<ActivateAccountCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ActivateAccountCommandValidator"/> class.
    /// </summary>
    public ActivateAccountCommandValidator()
    {
        RuleFor(v => v.Token).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Password).NotEmpty().MaximumLength(200);
        RuleFor(v => v.ConfirmPassword).NotEmpty().MaximumLength(200);
        RuleFor(v => v.FirstName).MaximumLength(200).When(v => v.FirstName != null);
        RuleFor(v => v.LastName).MaximumLength(200).When(v => v.LastName != null);
        RuleFor(v => v.PhoneNumber).MaximumLength(200).When(v => v.PhoneNumber != null);
        RuleFor(v => v.ProfileImageUrl).MaximumLength(200).When(v => v.ProfileImageUrl != null);
        RuleFor(v => v.CustomFieldValues).NotEmpty().When(v => v.CustomFieldValues != null);
    }
}
