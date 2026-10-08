using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RequestPhoneOtpLoginCommandValidator.
/// </summary>
public sealed class RequestPhoneOtpLoginCommandValidator : AbstractValidator<RequestPhoneOtpLoginCommand>
{
    public RequestPhoneOtpLoginCommandValidator()
    {
            RuleFor(v => v.Identifier).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantId).MaximumLength(200);
        }
}
