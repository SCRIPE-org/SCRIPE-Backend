using FluentValidation;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Validator for RejectQrSessionCommand.
/// </summary>
public sealed class RejectQrSessionCommandValidator : AbstractValidator<RejectQrSessionCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RejectQrSessionCommandValidator"/> class.
    /// </summary>
    public RejectQrSessionCommandValidator()
    {
        RuleFor(v => v.SessionToken).NotEmpty().MaximumLength(200);
    }
}
