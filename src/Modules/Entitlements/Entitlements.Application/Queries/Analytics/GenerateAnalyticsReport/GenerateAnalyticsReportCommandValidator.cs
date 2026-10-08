using FluentValidation;

namespace Entitlements.Application.Queries.Analytics.GenerateAnalyticsReport;

/// <summary>
/// Validator for GenerateAnalyticsReportCommandValidator.
/// </summary>
public sealed class GenerateAnalyticsReportCommandValidator : AbstractValidator<GenerateAnalyticsReportCommand>
{
    public GenerateAnalyticsReportCommandValidator()
    {
            RuleFor(v => v.Currency).NotEmpty().MaximumLength(200);
        }
}
