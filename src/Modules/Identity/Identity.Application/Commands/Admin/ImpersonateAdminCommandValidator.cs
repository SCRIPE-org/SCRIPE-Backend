using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for ImpersonateAdminCommandValidator.
/// </summary>
public sealed class ImpersonateAdminCommandValidator : AbstractValidator<ImpersonateAdminCommand>
{
    public ImpersonateAdminCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty().MaximumLength(200);
        }
}
