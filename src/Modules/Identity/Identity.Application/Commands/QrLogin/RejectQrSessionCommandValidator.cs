using FluentValidation;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Validator for RejectQrSessionCommandValidator.
/// </summary>
public sealed class RejectQrSessionCommandValidator : AbstractValidator<RejectQrSessionCommand>
{
    public RejectQrSessionCommandValidator()
    {
            RuleFor(v => v.SessionToken).NotEmpty().MaximumLength(200);
        }
}
