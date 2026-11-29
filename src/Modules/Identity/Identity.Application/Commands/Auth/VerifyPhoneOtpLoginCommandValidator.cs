using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for VerifyPhoneOtpLoginCommand.
/// </summary>
public sealed class VerifyPhoneOtpLoginCommandValidator
    : AbstractValidator<VerifyPhoneOtpLoginCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyPhoneOtpLoginCommandValidator"/> class.
    /// </summary>
    public VerifyPhoneOtpLoginCommandValidator()
    {
        RuleFor(v => v.Identifier).NotEmpty().MaximumLength(200);
        RuleFor(v => v.TenantId).MaximumLength(200).When(v => v.TenantId != null);
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
