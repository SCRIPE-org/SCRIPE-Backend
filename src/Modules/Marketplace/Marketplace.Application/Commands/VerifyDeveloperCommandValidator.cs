using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for VerifyDeveloperCommand.
/// </summary>
public sealed class VerifyDeveloperCommandValidator : AbstractValidator<VerifyDeveloperCommand>
{
    public VerifyDeveloperCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
