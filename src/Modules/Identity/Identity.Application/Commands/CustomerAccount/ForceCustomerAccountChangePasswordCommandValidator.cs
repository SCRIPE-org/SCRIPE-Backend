using FluentValidation;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Validator for <see cref="ForceCustomerAccountChangePasswordCommand"/>.
/// </summary>
public sealed class ForceCustomerAccountChangePasswordCommandValidator
    : AbstractValidator<ForceCustomerAccountChangePasswordCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ForceCustomerAccountChangePasswordCommandValidator"/> class.
    /// </summary>
    public ForceCustomerAccountChangePasswordCommandValidator()
    {
        RuleFor(v => v.NewPassword)
            .NotEmpty()
            .WithMessage("New password is required.")
            .MaximumLength(200);

        RuleFor(v => v.ConfirmPassword)
            .NotEmpty()
            .WithMessage("Confirm password is required.")
            .MaximumLength(200)
            .Equal(v => v.NewPassword)
            .WithMessage("New password and confirmation password must match.");

        RuleFor(v => v.IdempotencyKey).MaximumLength(200).When(v => v.IdempotencyKey != null);
    }
}
