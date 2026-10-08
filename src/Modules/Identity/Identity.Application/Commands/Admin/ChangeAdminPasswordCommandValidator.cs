using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for ChangeAdminPasswordCommandValidator.
/// </summary>
public sealed class ChangeAdminPasswordCommandValidator : AbstractValidator<ChangeAdminPasswordCommand>
{
    public ChangeAdminPasswordCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CurrentPassword).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NewPassword).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
        }
}
