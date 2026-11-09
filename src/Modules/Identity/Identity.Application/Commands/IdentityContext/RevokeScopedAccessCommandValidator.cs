using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for RevokeScopedAccessCommand.
/// </summary>
public sealed class RevokeScopedAccessCommandValidator
    : AbstractValidator<RevokeScopedAccessCommand>
{
    public RevokeScopedAccessCommandValidator()
    {
        RuleFor(v => v.GrantId).NotEmpty();
    }
}
