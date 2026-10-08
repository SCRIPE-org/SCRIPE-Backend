using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for CompleteSamlLoginCommandValidator.
/// </summary>
public sealed class CompleteSamlLoginCommandValidator : AbstractValidator<CompleteSamlLoginCommand>
{
    public CompleteSamlLoginCommandValidator()
    {
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.State).NotEmpty().MaximumLength(200);
        }
}
