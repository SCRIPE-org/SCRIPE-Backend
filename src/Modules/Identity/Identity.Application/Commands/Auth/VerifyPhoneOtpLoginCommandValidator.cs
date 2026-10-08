using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for VerifyPhoneOtpLoginCommandValidator.
/// </summary>
public sealed class VerifyPhoneOtpLoginCommandValidator : AbstractValidator<VerifyPhoneOtpLoginCommand>
{
    public VerifyPhoneOtpLoginCommandValidator()
    {
            RuleFor(v => v.Identifier).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantId).MaximumLength(200);
            RuleFor(v => v.DeviceInfo).MaximumLength(200);
            RuleFor(v => v.IpAddress).MaximumLength(200);
        }
}
