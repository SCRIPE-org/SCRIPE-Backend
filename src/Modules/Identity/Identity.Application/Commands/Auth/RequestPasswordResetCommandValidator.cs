using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RequestPasswordResetCommand.
/// </summary>
public sealed class RequestPasswordResetCommandValidator
    : AbstractValidator<RequestPasswordResetCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RequestPasswordResetCommandValidator"/> class.
    /// </summary>
    public RequestPasswordResetCommandValidator()
    {
        RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
    }
}
