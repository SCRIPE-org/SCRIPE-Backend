using FluentValidation;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Validator for CreateQrSessionCommandValidator.
/// </summary>
public sealed class CreateQrSessionCommandValidator : AbstractValidator<CreateQrSessionCommand>
{
    public CreateQrSessionCommandValidator()
    {
            RuleFor(v => v.TenantId).MaximumLength(200);
            RuleFor(v => v.IpAddress).MaximumLength(200);
            RuleFor(v => v.UserAgent).MaximumLength(200);
        }
}
