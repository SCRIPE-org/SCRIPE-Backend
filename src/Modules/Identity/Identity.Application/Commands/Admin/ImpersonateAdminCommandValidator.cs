using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for ImpersonateAdminCommand.
/// </summary>
public sealed class ImpersonateAdminCommandValidator : AbstractValidator<ImpersonateAdminCommand>
{
    public ImpersonateAdminCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
    }
}
