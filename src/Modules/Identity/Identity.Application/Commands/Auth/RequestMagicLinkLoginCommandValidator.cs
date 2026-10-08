using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RequestMagicLinkLoginCommandValidator.
/// </summary>
public sealed class RequestMagicLinkLoginCommandValidator : AbstractValidator<RequestMagicLinkLoginCommand>
{
    public RequestMagicLinkLoginCommandValidator()
    {
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
        }
}
