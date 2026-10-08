using FluentValidation;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Validator for TestIdentityProviderConnectionCommandValidator.
/// </summary>
public sealed class TestIdentityProviderConnectionCommandValidator : AbstractValidator<TestIdentityProviderConnectionCommand>
{
    public TestIdentityProviderConnectionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
