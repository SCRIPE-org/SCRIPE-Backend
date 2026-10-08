using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for ResetAdminPasswordCommandValidator.
/// </summary>
public sealed class ResetAdminPasswordCommandValidator : AbstractValidator<ResetAdminPasswordCommand>
{
    public ResetAdminPasswordCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NewPassword).NotEmpty().MaximumLength(200);
        }
}
