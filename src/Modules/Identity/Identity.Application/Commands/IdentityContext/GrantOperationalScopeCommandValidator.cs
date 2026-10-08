using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for GrantOperationalScopeCommandValidator.
/// </summary>
public sealed class GrantOperationalScopeCommandValidator : AbstractValidator<GrantOperationalScopeCommand>
{
    public GrantOperationalScopeCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TargetKind).NotNull();
            RuleFor(v => v.TargetId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Reason).MaximumLength(200);
        }
}
