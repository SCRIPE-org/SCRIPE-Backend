using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RequestMagicLinkLoginCommand.
/// </summary>
public sealed class RequestMagicLinkLoginCommandValidator : AbstractValidator<RequestMagicLinkLoginCommand>
{
    public RequestMagicLinkLoginCommandValidator()
    {
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
    }
}
