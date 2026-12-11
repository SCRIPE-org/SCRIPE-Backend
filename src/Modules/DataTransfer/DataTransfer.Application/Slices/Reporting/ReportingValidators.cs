using DataTransfer.Application.Commands;
using DataTransfer.Application.Queries;
using FluentValidation;

namespace DataTransfer.Application.Validators;

/// <summary>
/// Validates <see cref="GenerateReportCommand"/> payloads.
/// </summary>
public sealed class GenerateReportCommandValidator : AbstractValidator<GenerateReportCommand>
{
    private const int MaxFilterEntries = 50;

    /// <summary>Configures validation rules for report generation requests.</summary>
    public GenerateReportCommandValidator()
    {
        RuleFor(x => x.Request).NotNull();
        When(
            x => x.Request is not null,
            () =>
            {
                RuleFor(x => x.Request.ReportKey).NotEmpty().MaximumLength(120);
                RuleFor(x => x.Request.Format).IsInEnum();
                RuleFor(x => x.Request.Locale)
                    .NotEmpty()
                    .MaximumLength(16)
                    .Must(DataTransferValidationHelpers.IsSupportedLocale)
                    .WithMessage("Locale must be 'en' or 'ar'.");
                RuleFor(x => x.Request.TimeZoneId)
                    .MaximumLength(128)
                    .Must(DataTransferValidationHelpers.IsValidTimeZoneId)
                    .When(x => !string.IsNullOrWhiteSpace(x.Request.TimeZoneId))
                    .WithMessage("TimeZoneId must be a valid IANA or Windows timezone identifier.");
                RuleFor(x => x.Request.Orientation)
                    .IsInEnum()
                    .When(x => x.Request.Orientation.HasValue);
                RuleFor(x => x.Request.Search).MaximumLength(256);
                RuleFor(x => x.Request.FilenamePrefix).MaximumLength(120);
                RuleFor(x => x.Request)
                    .Must(r =>
                    {
                        var from = r.FromUtc ?? r.DateFrom;
                        var to = r.ToUtc ?? r.DateTo;
                        return !from.HasValue || !to.HasValue || to.Value >= from.Value;
                    })
                    .WithMessage("ToUtc/DateTo must be greater than or equal to FromUtc/DateFrom.");
                RuleFor(x => x.Request.Filters)
                    .Must(f => f is null || f.Count <= MaxFilterEntries)
                    .WithMessage(
                        $"At most {MaxFilterEntries} report filter entries are permitted."
                    );
            }
        );
    }
}

/// <summary>
/// Validates <see cref="DownloadReportJobQuery"/> identifiers.
/// </summary>
public sealed class DownloadReportJobQueryValidator : AbstractValidator<DownloadReportJobQuery>
{
    /// <summary>Configures validation rules for report download queries.</summary>
    public DownloadReportJobQueryValidator()
    {
        RuleFor(x => x.JobId).NotEmpty();
    }
}
