using FluentValidation;

namespace Entitlements.Application.Queries.Analytics.ExportAnalytics;

/// <summary>
/// Validator for ExportAnalyticsCommand.
/// </summary>
public sealed class ExportAnalyticsCommandValidator : AbstractValidator<ExportAnalyticsCommand>
{
    public ExportAnalyticsCommandValidator()
    {
            RuleFor(v => v.Format).NotEmpty().MaximumLength(200);
    }
}
