using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for <see cref="ResetUserPasswordCommand"/>.
/// </summary>
public sealed class ResetUserPasswordCommandValidator
    : AbstractValidator<ResetUserPasswordCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ResetUserPasswordCommandValidator"/> class.
    /// </summary>
    public ResetUserPasswordCommandValidator()
    {
        RuleFor(v => v.UserId).NotEmpty();
        RuleFor(v => v.Reason).MaximumLength(500);
    }
}
