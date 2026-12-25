using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for ImpersonateAdminCommand.
/// </summary>
public sealed class ImpersonateUserCommandValidator : AbstractValidator<ImpersonateUserCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ImpersonateAdminCommandValidator"/> class.
    /// </summary>
    public ImpersonateUserCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
    }
}
