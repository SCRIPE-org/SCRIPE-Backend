using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RequestMagicLinkLoginCommand.
/// </summary>
public sealed class RequestMagicLinkLoginCommandValidator
    : AbstractValidator<RequestMagicLinkLoginCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RequestMagicLinkLoginCommandValidator"/> class.
    /// </summary>
    public RequestMagicLinkLoginCommandValidator()
    {
        RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
        RuleFor(v => v.TenantId).MaximumLength(200).When(v => v.TenantId != null);
    }
}
