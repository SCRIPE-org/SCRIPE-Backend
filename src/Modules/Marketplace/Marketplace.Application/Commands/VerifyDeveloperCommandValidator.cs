using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for VerifyDeveloperCommandValidator.
/// </summary>
public sealed class VerifyDeveloperCommandValidator : AbstractValidator<VerifyDeveloperCommand>
{
    public VerifyDeveloperCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
        }
}
