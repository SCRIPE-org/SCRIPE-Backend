using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for <see cref="ResetAdminPasswordCommand"/>.
/// </summary>
public sealed class ResetUserPasswordCommandValidator
    : AbstractValidator<ResetUserPasswordCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ResetAdminPasswordCommandValidator"/> class.
    /// </summary>
    public ResetUserPasswordCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.Reason).MaximumLength(500);
    }
}
