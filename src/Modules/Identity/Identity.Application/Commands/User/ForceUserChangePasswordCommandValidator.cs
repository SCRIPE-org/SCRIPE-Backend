using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for <see cref="ForceUserChangePasswordCommand"/>.
/// </summary>
public sealed class ForceUserChangePasswordCommandValidator
    : AbstractValidator<ForceUserChangePasswordCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ForceUserChangePasswordCommandValidator"/> class.
    /// </summary>
    public ForceUserChangePasswordCommandValidator()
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
