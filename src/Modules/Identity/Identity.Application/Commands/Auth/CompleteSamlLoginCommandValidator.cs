using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for CompleteSamlLoginCommand.
/// </summary>
public sealed class CompleteSamlLoginCommandValidator : AbstractValidator<CompleteSamlLoginCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CompleteSamlLoginCommandValidator"/> class.
    /// </summary>
    public CompleteSamlLoginCommandValidator()
    {
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.State).NotEmpty().MaximumLength(200);
    }
}
