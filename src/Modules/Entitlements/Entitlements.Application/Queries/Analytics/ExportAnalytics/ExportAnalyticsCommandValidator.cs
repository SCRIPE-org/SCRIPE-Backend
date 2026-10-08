using FluentValidation;

namespace Entitlements.Application.Queries.Analytics.ExportAnalytics;

/// <summary>
/// Validator for ExportAnalyticsCommandValidator.
/// </summary>
public sealed class ExportAnalyticsCommandValidator : AbstractValidator<ExportAnalyticsCommand>
{
    public ExportAnalyticsCommandValidator()
    {
            RuleFor(v => v.Format).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IncludeMrrMovement).NotNull();
            RuleFor(v => v.IncludeCohort).NotNull();
            RuleFor(v => v.IncludeHealth).NotNull();
            RuleFor(v => v.IncludeForecast).NotNull();
        }
}
