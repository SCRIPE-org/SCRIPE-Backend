using FluentValidation;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Validator for RejectQrSessionCommand.
/// </summary>
public sealed class RejectQrSessionCommandValidator : AbstractValidator<RejectQrSessionCommand>
{
    public RejectQrSessionCommandValidator()
    {
            RuleFor(v => v.SessionToken).NotEmpty().MaximumLength(200);
    }
}
