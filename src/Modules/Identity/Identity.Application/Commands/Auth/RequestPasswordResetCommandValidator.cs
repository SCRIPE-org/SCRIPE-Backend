using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RequestPasswordResetCommand.
/// </summary>
public sealed class RequestPasswordResetCommandValidator : AbstractValidator<RequestPasswordResetCommand>
{
    public RequestPasswordResetCommandValidator()
    {
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
    }
}
