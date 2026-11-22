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
        RuleFor(v => v.Identifier).NotEmpty().MaximumLength(200);
        RuleFor(v => v.TenantId).MaximumLength(200).When(v => v.TenantId != null);
    }
}
