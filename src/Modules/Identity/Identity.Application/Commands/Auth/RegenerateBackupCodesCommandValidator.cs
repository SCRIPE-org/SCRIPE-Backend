using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RegenerateBackupCodesCommand.
/// </summary>
public sealed class RegenerateBackupCodesCommandValidator
    : AbstractValidator<RegenerateBackupCodesCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RegenerateBackupCodesCommandValidator"/> class.
    /// </summary>
    public RegenerateBackupCodesCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.TwoFactorCode).NotEmpty().MaximumLength(200);
    }
}
