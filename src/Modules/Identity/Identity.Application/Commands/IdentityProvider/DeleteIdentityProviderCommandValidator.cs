using FluentValidation;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Validator for DeleteIdentityProviderCommandValidator.
/// </summary>
public sealed class DeleteIdentityProviderCommandValidator : AbstractValidator<DeleteIdentityProviderCommand>
{
    public DeleteIdentityProviderCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
