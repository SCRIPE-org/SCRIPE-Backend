using FluentValidation;

namespace Entitlements.Application.Queries.Analytics.GetReportPreference;

/// <summary>
/// Validator for UpdateReportPreferenceCommandValidator.
/// </summary>
public sealed class UpdateReportPreferenceCommandValidator : AbstractValidator<UpdateReportPreferenceCommand>
{
    public UpdateReportPreferenceCommandValidator()
    {
            RuleFor(v => v.Cadence).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Email).MaximumLength(200);
            RuleFor(v => v.IncludeTenantBreakdown).NotNull();
            RuleFor(v => v.IncludeCohortAnalysis).NotNull();
            RuleFor(v => v.IncludeHealthScores).NotNull();
            RuleFor(v => v.IncludeForecasting).NotNull();
            RuleFor(v => v.Currency).NotEmpty().MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
