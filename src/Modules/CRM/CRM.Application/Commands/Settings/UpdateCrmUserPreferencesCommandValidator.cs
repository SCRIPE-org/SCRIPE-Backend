using Core.Application.Idempotency;
using FluentValidation;

namespace CRM.Application.Commands.Settings;

/// <summary>
/// FluentValidation validator for <see cref="UpdateCrmUserPreferencesCommand"/>.
/// </summary>
public sealed class UpdateCrmUserPreferencesCommandValidator
    : AbstractValidator<UpdateCrmUserPreferencesCommand>
{
    /// <summary>
    /// Initializes validation rules for updating per-user CRM workspace preferences.
    /// </summary>
    public UpdateCrmUserPreferencesCommandValidator()
    {
        RuleFor(x => x.OverrideCurrencyCode)
            .Length(3)
            .WithMessage("OverrideCurrencyCode must be a 3-letter ISO 4217 currency code.")
            .When(x => !string.IsNullOrWhiteSpace(x.OverrideCurrencyCode));

        RuleFor(x => x.DefaultDealViewMode)
            .NotEmpty()
            .WithMessage("DefaultDealViewMode is required.")
            .MaximumLength(32);

        RuleFor(x => x.DefaultPipelineCode)
            .NotEmpty()
            .WithMessage("DefaultPipelineCode is required.")
            .MaximumLength(64);

        RuleFor(x => x.CardDensity)
            .NotEmpty()
            .WithMessage("CardDensity is required.")
            .MaximumLength(32);

        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
