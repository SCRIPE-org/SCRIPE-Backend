using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for VerifyMagicLinkLoginCommand.
/// </summary>
public sealed class VerifyMagicLinkLoginCommandValidator : AbstractValidator<VerifyMagicLinkLoginCommand>
{
    public VerifyMagicLinkLoginCommandValidator()
    {
            RuleFor(v => v.Token).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DeviceInfo).MaximumLength(200).When(v => v.DeviceInfo != null);
            RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
