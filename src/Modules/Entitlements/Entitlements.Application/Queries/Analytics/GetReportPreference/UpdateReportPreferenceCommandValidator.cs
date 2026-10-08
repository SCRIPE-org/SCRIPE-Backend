using FluentValidation;

namespace Entitlements.Application.Queries.Analytics.GetReportPreference;

/// <summary>
/// Validator for UpdateReportPreferenceCommand.
/// </summary>
public sealed class UpdateReportPreferenceCommandValidator : AbstractValidator<UpdateReportPreferenceCommand>
{
    public UpdateReportPreferenceCommandValidator()
    {
            RuleFor(v => v.Cadence).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Email).MaximumLength(200).When(v => v.Email != null);
            RuleFor(v => v.Currency).NotEmpty().MaximumLength(200);
    }
}
