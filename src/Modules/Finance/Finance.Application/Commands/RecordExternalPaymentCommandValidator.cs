using FluentValidation;

namespace Finance.Application.Commands;

/// <summary>
/// Validator for RecordExternalPaymentCommandValidator.
/// </summary>
public sealed class RecordExternalPaymentCommandValidator : AbstractValidator<RecordExternalPaymentCommand>
{
    public RecordExternalPaymentCommandValidator()
    {
            RuleFor(v => v.PayerPartyId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ReservationId).MaximumLength(200);
            RuleFor(v => v.SchedulableResourceId).MaximumLength(200);
            RuleFor(v => v.FacilityResourceProfileId).MaximumLength(200);
            RuleFor(v => v.Method).NotNull();
            RuleFor(v => v.CurrencyCode).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Amount).NotEmpty();
            RuleFor(v => v.IdempotencyKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ExternalReference).MaximumLength(200);
            RuleFor(v => v.Reason).MaximumLength(200);
        }
}
