using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RequestPhoneOtpLoginCommand.
/// </summary>
public sealed class RequestPhoneOtpLoginCommandValidator
    : AbstractValidator<RequestPhoneOtpLoginCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RequestPhoneOtpLoginCommandValidator"/> class.
    /// </summary>
    public RequestPhoneOtpLoginCommandValidator()
    {
        RuleFor(v => v.Identifier).NotEmpty();
    }
}
