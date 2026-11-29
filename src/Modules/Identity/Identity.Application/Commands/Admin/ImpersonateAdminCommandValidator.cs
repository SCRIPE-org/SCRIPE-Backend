using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for ImpersonateAdminCommand.
/// </summary>
public sealed class ImpersonateAdminCommandValidator : AbstractValidator<ImpersonateAdminCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ImpersonateAdminCommandValidator"/> class.
    /// </summary>
    public ImpersonateAdminCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
    }
}
