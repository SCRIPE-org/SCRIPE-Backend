using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for <see cref="ResetUserMfaCommand"/>.
/// </summary>
public sealed class ResetUserMfaCommandValidator : AbstractValidator<ResetUserMfaCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ResetUserMfaCommandValidator"/> class.
    /// </summary>
    public ResetUserMfaCommandValidator()
    {
        RuleFor(v => v.UserId).NotEmpty();
        RuleFor(v => v.Reason).MaximumLength(500).When(v => v.Reason != null);
    }
}
