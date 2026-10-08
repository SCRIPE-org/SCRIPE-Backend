using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RequestPhoneOtpLoginCommand.
/// </summary>
public sealed class RequestPhoneOtpLoginCommandValidator : AbstractValidator<RequestPhoneOtpLoginCommand>
{
    public RequestPhoneOtpLoginCommandValidator()
    {
            RuleFor(v => v.Identifier).NotEmpty();
    }
}
