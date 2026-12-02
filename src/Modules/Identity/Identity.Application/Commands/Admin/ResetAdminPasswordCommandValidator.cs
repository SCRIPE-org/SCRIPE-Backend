using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for <see cref="ResetAdminPasswordCommand"/>.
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
        RuleFor(v => v.Reason).MaximumLength(500);
    }
}
