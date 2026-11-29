using FluentValidation;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Validator for ApproveQrSessionCommand.
/// </summary>
public sealed class ApproveQrSessionCommandValidator : AbstractValidator<ApproveQrSessionCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ApproveQrSessionCommandValidator"/> class.
    /// </summary>
    public ApproveQrSessionCommandValidator()
    {
        RuleFor(v => v.SessionToken).NotEmpty().MaximumLength(200);
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
