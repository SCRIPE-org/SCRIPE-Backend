using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for AdminVerifyResetOtpCommand.
/// </summary>
public sealed class AdminVerifyResetOtpCommandValidator
    : AbstractValidator<AdminVerifyResetOtpCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminVerifyResetOtpCommandValidator"/> class.
    /// </summary>
    public AdminVerifyResetOtpCommandValidator()
    {
        RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
    }
}
