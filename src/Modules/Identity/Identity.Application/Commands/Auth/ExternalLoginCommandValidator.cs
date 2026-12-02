using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for ExternalLoginCommand.
/// </summary>
public sealed class ExternalLoginCommandValidator : AbstractValidator<ExternalLoginCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExternalLoginCommandValidator"/> class.
    /// </summary>
    public ExternalLoginCommandValidator()
    {
        RuleFor(v => v.Provider).NotEmpty().MaximumLength(50);
        RuleFor(v => v.Token).NotEmpty().MaximumLength(8192);
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
