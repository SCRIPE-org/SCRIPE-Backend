using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for RevokeScopedAccessCommandValidator.
/// </summary>
public sealed class RevokeScopedAccessCommandValidator : AbstractValidator<RevokeScopedAccessCommand>
{
    public RevokeScopedAccessCommandValidator()
    {
            RuleFor(v => v.GrantId).NotEmpty().MaximumLength(200);
        }
}
