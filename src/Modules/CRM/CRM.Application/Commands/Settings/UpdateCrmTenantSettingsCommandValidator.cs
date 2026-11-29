using Core.Application.Idempotency;
using FluentValidation;

namespace CRM.Application.Commands.Settings;

/// <summary>
/// FluentValidation validator for <see cref="UpdateCrmTenantSettingsCommand"/>.
/// </summary>
public sealed class UpdateCrmTenantSettingsCommandValidator
    : AbstractValidator<UpdateCrmTenantSettingsCommand>
{
    /// <summary>
    /// Initializes validation rules for updating tenant-wide CRM governance settings.
    /// </summary>
    public UpdateCrmTenantSettingsCommandValidator()
    {
        RuleFor(x => x.BaseCurrencyCode)
            .NotEmpty()
            .WithMessage("BaseCurrencyCode is required.")
            .Length(3)
            .WithMessage("BaseCurrencyCode must be a 3-letter ISO 4217 currency code.");

        RuleFor(x => x.DefaultDealCurrencyCode)
            .NotEmpty()
            .WithMessage("DefaultDealCurrencyCode is required.")
            .Length(3)
            .WithMessage("DefaultDealCurrencyCode must be a 3-letter ISO 4217 currency code.");

        RuleFor(x => x.StageGateStrictness)
            .NotEmpty()
            .WithMessage("StageGateStrictness is required.")
            .MaximumLength(32);

        RuleFor(x => x.DefaultLeadSource)
            .NotEmpty()
            .WithMessage("DefaultLeadSource is required.")
            .MaximumLength(64);

        RuleFor(x => x.SlaLeadResponseHours)
            .InclusiveBetween(1, 720)
            .WithMessage("SlaLeadResponseHours must be between 1 and 720 hours.");

        RuleFor(x => x.StalledDealThresholdDays)
            .InclusiveBetween(1, 365)
            .WithMessage("StalledDealThresholdDays must be between 1 and 365 days.");

        RuleFor(x => x.CustomFieldsConfigJson)
            .MaximumLength(65536)
            .WithMessage("CustomFieldsConfigJson must not exceed 65,536 characters.")
            .When(x => x.CustomFieldsConfigJson is not null);

        RuleFor(x => x.ExchangeRatesJson)
            .MaximumLength(65536)
            .WithMessage("ExchangeRatesJson must not exceed 65,536 characters.")
            .When(x => x.ExchangeRatesJson is not null);

        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
