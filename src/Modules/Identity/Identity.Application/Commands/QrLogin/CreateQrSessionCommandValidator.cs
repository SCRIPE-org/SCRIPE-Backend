using FluentValidation;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Validator for CreateQrSessionCommand.
/// </summary>
public sealed class CreateQrSessionCommandValidator : AbstractValidator<CreateQrSessionCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreateQrSessionCommandValidator"/> class.
    /// </summary>
    public CreateQrSessionCommandValidator()
    {
        RuleFor(v => v.TenantId).MaximumLength(200).When(v => v.TenantId != null);
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
