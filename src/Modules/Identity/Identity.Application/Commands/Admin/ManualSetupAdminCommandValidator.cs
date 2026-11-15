using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for ManualSetupAdminCommand.
/// </summary>
public sealed class ManualSetupAdminCommandValidator : AbstractValidator<ManualSetupAdminCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ManualSetupAdminCommandValidator"/> class.
    /// </summary>
    public ManualSetupAdminCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.NewPassword).NotEmpty().MaximumLength(200);
        RuleFor(v => v.ConfirmPassword).NotEmpty().MaximumLength(200);
    }
}
