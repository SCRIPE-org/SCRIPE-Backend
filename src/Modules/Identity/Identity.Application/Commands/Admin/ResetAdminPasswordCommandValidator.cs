using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for ResetAdminPasswordCommand.
/// </summary>
public sealed class ResetAdminPasswordCommandValidator
    : AbstractValidator<ResetAdminPasswordCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ResetAdminPasswordCommandValidator"/> class.
    /// </summary>
    public ResetAdminPasswordCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.NewPassword).NotEmpty().MaximumLength(200);
    }
}
