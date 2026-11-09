using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for RevokeOperationalScopeCommand.
/// </summary>
public sealed class RevokeOperationalScopeCommandValidator
    : AbstractValidator<RevokeOperationalScopeCommand>
{
    public RevokeOperationalScopeCommandValidator()
    {
        RuleFor(v => v.GrantId).NotEmpty();
    }
}
