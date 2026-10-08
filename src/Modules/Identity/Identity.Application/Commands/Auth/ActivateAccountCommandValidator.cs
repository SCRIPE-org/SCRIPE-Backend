using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for ActivateAccountCommandValidator.
/// </summary>
public sealed class ActivateAccountCommandValidator : AbstractValidator<ActivateAccountCommand>
{
    public ActivateAccountCommandValidator()
    {
            RuleFor(v => v.Token).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Password).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ConfirmPassword).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
        }
}
