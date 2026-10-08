using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RegenerateBackupCodesCommand.
/// </summary>
public sealed class RegenerateBackupCodesCommandValidator : AbstractValidator<RegenerateBackupCodesCommand>
{
    public RegenerateBackupCodesCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
            RuleFor(v => v.TwoFactorCode).NotEmpty().MaximumLength(200);
    }
}
