using FluentValidation;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Validator for ApproveQrSessionCommand.
/// </summary>
public sealed class ApproveQrSessionCommandValidator : AbstractValidator<ApproveQrSessionCommand>
{
    public ApproveQrSessionCommandValidator()
    {
            RuleFor(v => v.SessionToken).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DeviceInfo).MaximumLength(200).When(v => v.DeviceInfo != null);
            RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
