using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for ProcessOidcCallbackCommand.
/// </summary>
public sealed class ProcessOidcCallbackCommandValidator
    : AbstractValidator<ProcessOidcCallbackCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ProcessOidcCallbackCommandValidator"/> class.
    /// </summary>
    public ProcessOidcCallbackCommandValidator()
    {
        RuleFor(v => v.ProviderId).NotEmpty();
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.CodeVerifier).NotEmpty().MaximumLength(200);
        RuleFor(v => v.State).NotEmpty().MaximumLength(200);
        RuleFor(v => v.CallbackUrl).NotEmpty().MaximumLength(200);
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
