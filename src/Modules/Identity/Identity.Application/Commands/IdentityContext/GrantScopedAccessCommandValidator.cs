using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for GrantScopedAccessCommand.
/// </summary>
public sealed class GrantScopedAccessCommandValidator : AbstractValidator<GrantScopedAccessCommand>
{
    public GrantScopedAccessCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
            RuleFor(v => v.PermissionResource).NotEmpty().MaximumLength(200);
            RuleFor(v => v.PermissionAction).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Scope).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}
