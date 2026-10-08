using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for VerifyPhoneOtpLoginCommand.
/// </summary>
public sealed class VerifyPhoneOtpLoginCommandValidator : AbstractValidator<VerifyPhoneOtpLoginCommand>
{
    public VerifyPhoneOtpLoginCommandValidator()
    {
            RuleFor(v => v.Identifier).NotEmpty();
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DeviceInfo).MaximumLength(200).When(v => v.DeviceInfo != null);
            RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
