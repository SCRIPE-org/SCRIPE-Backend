using FluentValidation;

namespace Finance.Application.Commands;

/// <summary>
/// Validator for RecordExternalPaymentCommand.
/// </summary>
public sealed class RecordExternalPaymentCommandValidator : AbstractValidator<RecordExternalPaymentCommand>
{
    public RecordExternalPaymentCommandValidator()
    {
            RuleFor(v => v.PayerPartyId).NotEmpty();
            RuleFor(v => v.CurrencyCode).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IdempotencyKey).NotEmpty();
            RuleFor(v => v.ExternalReference).MaximumLength(200).When(v => v.ExternalReference != null);
            RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}
