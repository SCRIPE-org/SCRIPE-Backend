using Core.Application.DataExchange;
using DataTransfer.Application.Commands;
using DataTransfer.Application.DTOs;
using DataTransfer.Application.Queries;
using FluentValidation;

namespace DataTransfer.Application.Validators;

internal static class DataTransferValidationHelpers
{
    public const int MaxMappingsPerSheet = 200;
    public const int MaxSheetsPerWorkbook = 25;
    public const int MaxSelectedColumns = 200;

    public static bool IsSupportedFormat(string? format) =>
        !string.IsNullOrWhiteSpace(format)
        && (
            format.Equals("xlsx", StringComparison.OrdinalIgnoreCase)
            || format.Equals("csv", StringComparison.OrdinalIgnoreCase)
            || format.Equals("tsv", StringComparison.OrdinalIgnoreCase)
        );

    public static bool IsSupportedLocale(string? locale) =>
        !string.IsNullOrWhiteSpace(locale)
        && (
            locale.Equals("en", StringComparison.OrdinalIgnoreCase)
            || locale.Equals("ar", StringComparison.OrdinalIgnoreCase)
        );

    public static bool IsValidTimeZoneId(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            return true;

        return TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId.Trim(), out _);
    }

    public static void ConfigureMappingRules(
        IRuleBuilderInitial<DataExchangeColumnMapping, DataExchangeColumnMapping> rule
    )
    {
        rule.ChildRules(m =>
        {
            m.RuleFor(x => x.SourceColumnHeader).NotEmpty().MaximumLength(200);
            m.RuleFor(x => x.TargetFieldKey).NotEmpty().MaximumLength(128);
        });
    }
}

/// <summary>
/// Validates <see cref="GetDataExchangeDescriptorQuery"/>.
/// </summary>
public sealed class GetDataExchangeDescriptorQueryValidator
    : AbstractValidator<GetDataExchangeDescriptorQuery>
{
    public GetDataExchangeDescriptorQueryValidator()
    {
        RuleFor(x => x.EntityKey).NotEmpty().MaximumLength(128);
    }
}

/// <summary>
/// Validates <see cref="GenerateDataExchangeTemplateQuery"/>.
/// </summary>
public sealed class GenerateDataExchangeTemplateQueryValidator
    : AbstractValidator<GenerateDataExchangeTemplateQuery>
{
    public GenerateDataExchangeTemplateQueryValidator()
    {
        RuleFor(x => x.EntityKey).NotEmpty().MaximumLength(128);
        RuleFor(x => x.Format)
            .NotEmpty()
            .MaximumLength(16)
            .Must(DataTransferValidationHelpers.IsSupportedFormat)
            .WithMessage("Format must be 'xlsx', 'csv', or 'tsv'.");
        RuleFor(x => x.Locale)
            .NotEmpty()
            .MaximumLength(16)
            .Must(DataTransferValidationHelpers.IsSupportedLocale)
            .WithMessage("Locale must be 'en' or 'ar'.");
        RuleFor(x => x.EntityKeys)
            .Must(keys =>
                keys is null || keys.Count <= DataTransferValidationHelpers.MaxSheetsPerWorkbook
            )
            .WithMessage(
                $"At most {DataTransferValidationHelpers.MaxSheetsPerWorkbook} entity keys may be requested."
            );
        RuleForEach(x => x.EntityKeys)
            .NotEmpty()
            .MaximumLength(128)
            .When(x => x.EntityKeys is not null);
    }
}

/// <summary>
/// Validates <see cref="InspectDataExchangeUploadCommand"/>.
/// </summary>
public sealed class InspectDataExchangeUploadCommandValidator
    : AbstractValidator<InspectDataExchangeUploadCommand>
{
    public InspectDataExchangeUploadCommandValidator()
    {
        RuleFor(x => x.EntityKey).NotEmpty().MaximumLength(128);
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(260);
        RuleFor(x => x.FileStream).NotNull();
    }
}

/// <summary>
/// Validates <see cref="DryRunDataExchangeQuery"/>.
/// </summary>
public sealed class DryRunDataExchangeQueryValidator : AbstractValidator<DryRunDataExchangeQuery>
{
    public DryRunDataExchangeQueryValidator()
    {
        RuleFor(x => x.Request).NotNull();
        When(
            x => x.Request is not null,
            () =>
            {
                RuleFor(x => x.Request.UploadId).NotEmpty();
                RuleFor(x => x.Request.EntityKey).NotEmpty().MaximumLength(128);
                RuleFor(x => x.Request.Format)
                    .NotEmpty()
                    .MaximumLength(16)
                    .Must(DataTransferValidationHelpers.IsSupportedFormat)
                    .WithMessage("Format must be 'xlsx', 'csv', or 'tsv'.");
                RuleFor(x => x.Request.Mode).IsInEnum();
                RuleFor(x => x.Request.OnboardingMode).IsInEnum();
                RuleFor(x => x.Request.TimeZoneId)
                    .MaximumLength(128)
                    .Must(DataTransferValidationHelpers.IsValidTimeZoneId)
                    .When(x => !string.IsNullOrWhiteSpace(x.Request.TimeZoneId))
                    .WithMessage("TimeZoneId must be a valid IANA or Windows timezone identifier.");
                RuleFor(x => x.Request.Mappings)
                    .Must(m =>
                        m is null || m.Count <= DataTransferValidationHelpers.MaxMappingsPerSheet
                    )
                    .WithMessage(
                        $"At most {DataTransferValidationHelpers.MaxMappingsPerSheet} column mappings are permitted per sheet."
                    );
                RuleForEach(x => x.Request.Mappings)
                    .ChildRules(m =>
                    {
                        m.RuleFor(c => c.SourceColumnHeader).NotEmpty().MaximumLength(200);
                        m.RuleFor(c => c.TargetFieldKey).NotEmpty().MaximumLength(128);
                    })
                    .When(x => x.Request.Mappings is not null);
                RuleFor(x => x.Request.SheetMappings)
                    .Must(s =>
                        s is null || s.Count <= DataTransferValidationHelpers.MaxSheetsPerWorkbook
                    )
                    .WithMessage(
                        $"At most {DataTransferValidationHelpers.MaxSheetsPerWorkbook} sheets are permitted per workbook."
                    );
                RuleForEach(x => x.Request.SheetMappings)
                    .ChildRules(s =>
                    {
                        s.RuleFor(sh => sh.SheetName).NotEmpty().MaximumLength(64);
                        s.RuleFor(sh => sh.EntityKey).NotEmpty().MaximumLength(128);
                        s.RuleFor(sh => sh.Mode).IsInEnum();
                        s.RuleFor(sh => sh.Mappings)
                            .NotNull()
                            .Must(m =>
                                m.Count <= DataTransferValidationHelpers.MaxMappingsPerSheet
                            );
                        s.RuleForEach(sh => sh.Mappings)
                            .ChildRules(m =>
                            {
                                m.RuleFor(c => c.SourceColumnHeader).NotEmpty().MaximumLength(200);
                                m.RuleFor(c => c.TargetFieldKey).NotEmpty().MaximumLength(128);
                            });
                    })
                    .When(x => x.Request.SheetMappings is not null);
            }
        );
    }
}

/// <summary>
/// Validates <see cref="ExecuteDataExchangeImportCommand"/>.
/// </summary>
public sealed class ExecuteDataExchangeImportCommandValidator
    : AbstractValidator<ExecuteDataExchangeImportCommand>
{
    public ExecuteDataExchangeImportCommandValidator()
    {
        RuleFor(x => x.Request).NotNull();
        When(
            x => x.Request is not null,
            () =>
            {
                RuleFor(x => x.Request.UploadId).NotEmpty();
                RuleFor(x => x.Request.EntityKey).NotEmpty().MaximumLength(128);
                RuleFor(x => x.Request.Format)
                    .NotEmpty()
                    .MaximumLength(16)
                    .Must(DataTransferValidationHelpers.IsSupportedFormat)
                    .WithMessage("Format must be 'xlsx', 'csv', or 'tsv'.");
                RuleFor(x => x.Request.OriginalFileName).NotEmpty().MaximumLength(260);
                RuleFor(x => x.Request.Mode).IsInEnum();
                RuleFor(x => x.Request.OnboardingMode).IsInEnum();
                RuleFor(x => x.Request.TimeZoneId)
                    .MaximumLength(128)
                    .Must(DataTransferValidationHelpers.IsValidTimeZoneId)
                    .When(x => !string.IsNullOrWhiteSpace(x.Request.TimeZoneId))
                    .WithMessage("TimeZoneId must be a valid IANA or Windows timezone identifier.");
                RuleFor(x => x)
                    .Must(x =>
                        !(
                            x.Request.RunInBackground
                            && x.Request.OnboardingMode
                                == DataExchangeIdentityOnboardingMode.OneTimeAutoPassword
                        )
                    )
                    .WithMessage(
                        "OneTimeAutoPassword onboarding cannot be executed in background mode."
                    );
                RuleFor(x => x.Request.Mappings)
                    .Must(m =>
                        m is null || m.Count <= DataTransferValidationHelpers.MaxMappingsPerSheet
                    )
                    .WithMessage(
                        $"At most {DataTransferValidationHelpers.MaxMappingsPerSheet} column mappings are permitted per sheet."
                    );
                RuleForEach(x => x.Request.Mappings)
                    .ChildRules(m =>
                    {
                        m.RuleFor(c => c.SourceColumnHeader).NotEmpty().MaximumLength(200);
                        m.RuleFor(c => c.TargetFieldKey).NotEmpty().MaximumLength(128);
                    })
                    .When(x => x.Request.Mappings is not null);
                RuleFor(x => x.Request.SheetMappings)
                    .Must(s =>
                        s is null || s.Count <= DataTransferValidationHelpers.MaxSheetsPerWorkbook
                    )
                    .WithMessage(
                        $"At most {DataTransferValidationHelpers.MaxSheetsPerWorkbook} sheets are permitted per workbook."
                    );
                RuleForEach(x => x.Request.SheetMappings)
                    .ChildRules(s =>
                    {
                        s.RuleFor(sh => sh.SheetName).NotEmpty().MaximumLength(64);
                        s.RuleFor(sh => sh.EntityKey).NotEmpty().MaximumLength(128);
                        s.RuleFor(sh => sh.Mode).IsInEnum();
                        s.RuleFor(sh => sh.Mappings)
                            .NotNull()
                            .Must(m =>
                                m.Count <= DataTransferValidationHelpers.MaxMappingsPerSheet
                            );
                        s.RuleForEach(sh => sh.Mappings)
                            .ChildRules(m =>
                            {
                                m.RuleFor(c => c.SourceColumnHeader).NotEmpty().MaximumLength(200);
                                m.RuleFor(c => c.TargetFieldKey).NotEmpty().MaximumLength(128);
                            });
                    })
                    .When(x => x.Request.SheetMappings is not null);
            }
        );
    }
}

/// <summary>
/// Validates <see cref="ExecuteDataExchangeExportCommand"/>.
/// </summary>
public sealed class ExecuteDataExchangeExportCommandValidator
    : AbstractValidator<ExecuteDataExchangeExportCommand>
{
    public ExecuteDataExchangeExportCommandValidator()
    {
        RuleFor(x => x.Request).NotNull();
        When(
            x => x.Request is not null,
            () =>
            {
                RuleFor(x => x.Request.EntityKey).NotEmpty().MaximumLength(128);
                RuleFor(x => x.Request.Format)
                    .NotEmpty()
                    .MaximumLength(16)
                    .Must(DataTransferValidationHelpers.IsSupportedFormat)
                    .WithMessage("Format must be 'xlsx', 'csv', or 'tsv'.");
                RuleFor(x => x.Request.Locale)
                    .NotEmpty()
                    .MaximumLength(16)
                    .Must(DataTransferValidationHelpers.IsSupportedLocale)
                    .WithMessage("Locale must be 'en' or 'ar'.");
                RuleFor(x => x.Request.Search)
                    .MaximumLength(200)
                    .When(x => !string.IsNullOrEmpty(x.Request.Search));
                RuleFor(x => x.Request.SelectedColumns)
                    .Must(cols =>
                        cols is null
                        || cols.Count <= DataTransferValidationHelpers.MaxSelectedColumns
                    )
                    .WithMessage(
                        $"At most {DataTransferValidationHelpers.MaxSelectedColumns} selected columns may be specified."
                    );
                RuleForEach(x => x.Request.SelectedColumns)
                    .NotEmpty()
                    .MaximumLength(128)
                    .When(x => x.Request.SelectedColumns is not null);
            }
        );
    }
}

/// <summary>
/// Validates <see cref="ListDataExchangePresetsQuery"/>.
/// </summary>
public sealed class ListDataExchangePresetsQueryValidator
    : AbstractValidator<ListDataExchangePresetsQuery>
{
    public ListDataExchangePresetsQueryValidator()
    {
        RuleFor(x => x.EntityKey).MaximumLength(128).When(x => !string.IsNullOrEmpty(x.EntityKey));
        RuleFor(x => x.Search).MaximumLength(128).When(x => !string.IsNullOrEmpty(x.Search));
    }
}

/// <summary>
/// Validates <see cref="SaveDataExchangePresetCommand"/>.
/// </summary>
public sealed class SaveDataExchangePresetCommandValidator
    : AbstractValidator<SaveDataExchangePresetCommand>
{
    public SaveDataExchangePresetCommandValidator()
    {
        RuleFor(x => x.Request).NotNull();
        When(
            x => x.Request is not null,
            () =>
            {
                RuleFor(x => x.Request.EntityKey).NotEmpty().MaximumLength(128);
                RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(120);
                RuleFor(x => x.Request.ImportMode).IsInEnum();
                RuleFor(x => x.Request.Mappings)
                    .NotNull()
                    .Must(m => m.Count <= DataTransferValidationHelpers.MaxMappingsPerSheet)
                    .WithMessage(
                        $"At most {DataTransferValidationHelpers.MaxMappingsPerSheet} column mappings are permitted."
                    );
                RuleForEach(x => x.Request.Mappings)
                    .ChildRules(m =>
                    {
                        m.RuleFor(c => c.SourceColumnHeader).NotEmpty().MaximumLength(200);
                        m.RuleFor(c => c.TargetFieldKey).NotEmpty().MaximumLength(128);
                    })
                    .When(x => x.Request.Mappings is not null);
            }
        );
    }
}

/// <summary>
/// Validates <see cref="SetDefaultDataExchangePresetCommand"/>.
/// </summary>
public sealed class SetDefaultDataExchangePresetCommandValidator
    : AbstractValidator<SetDefaultDataExchangePresetCommand>
{
    public SetDefaultDataExchangePresetCommandValidator()
    {
        RuleFor(x => x.PresetId).NotEmpty();
    }
}

/// <summary>
/// Validates <see cref="DeleteDataExchangePresetCommand"/>.
/// </summary>
public sealed class DeleteDataExchangePresetCommandValidator
    : AbstractValidator<DeleteDataExchangePresetCommand>
{
    public DeleteDataExchangePresetCommandValidator()
    {
        RuleFor(x => x.PresetId).NotEmpty();
    }
}

/// <summary>
/// Validates <see cref="ListDataTransferJobsQuery"/>.
/// </summary>
public sealed class ListDataTransferJobsQueryValidator
    : AbstractValidator<ListDataTransferJobsQuery>
{
    public ListDataTransferJobsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.EntityKey).MaximumLength(128).When(x => !string.IsNullOrEmpty(x.EntityKey));
        RuleFor(x => x.Search).MaximumLength(128).When(x => !string.IsNullOrEmpty(x.Search));
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status.HasValue);
    }
}

/// <summary>
/// Validates <see cref="GetDataTransferJobQuery"/>.
/// </summary>
public sealed class GetDataTransferJobQueryValidator : AbstractValidator<GetDataTransferJobQuery>
{
    public GetDataTransferJobQueryValidator()
    {
        RuleFor(x => x.JobId).NotEmpty();
    }
}

/// <summary>
/// Validates <see cref="DownloadDataExchangeArtifactQuery"/>.
/// </summary>
public sealed class DownloadDataExchangeArtifactQueryValidator
    : AbstractValidator<DownloadDataExchangeArtifactQuery>
{
    public DownloadDataExchangeArtifactQueryValidator()
    {
        RuleFor(x => x.JobId).NotEmpty();
        RuleFor(x => x.ArtifactKind)
            .NotEmpty()
            .MaximumLength(32)
            .Must(k =>
                k.Equals("rejected", StringComparison.OrdinalIgnoreCase)
                || k.Equals("export", StringComparison.OrdinalIgnoreCase)
            )
            .WithMessage("ArtifactKind must be 'rejected' or 'export'.");
    }
}

/// <summary>
/// Validates <see cref="EnqueueDataExchangeExportCommand"/>.
/// </summary>
public sealed class EnqueueDataExchangeExportCommandValidator
    : AbstractValidator<EnqueueDataExchangeExportCommand>
{
    public EnqueueDataExchangeExportCommandValidator()
    {
        RuleFor(x => x.Request).NotNull();
        When(
            x => x.Request is not null,
            () =>
            {
                RuleFor(x => x.Request.EntityKey).NotEmpty().MaximumLength(128);
                RuleFor(x => x.Request.Format)
                    .NotEmpty()
                    .MaximumLength(16)
                    .Must(DataTransferValidationHelpers.IsSupportedFormat)
                    .WithMessage("Format must be 'xlsx', 'csv', or 'tsv'.");
                RuleFor(x => x.Request.Locale)
                    .NotEmpty()
                    .MaximumLength(16)
                    .Must(DataTransferValidationHelpers.IsSupportedLocale)
                    .WithMessage("Locale must be 'en' or 'ar'.");
                RuleFor(x => x.Request.Search)
                    .MaximumLength(200)
                    .When(x => !string.IsNullOrEmpty(x.Request.Search));
                RuleFor(x => x.Request.SelectedColumns)
                    .Must(cols =>
                        cols is null
                        || cols.Count <= DataTransferValidationHelpers.MaxSelectedColumns
                    )
                    .WithMessage(
                        $"At most {DataTransferValidationHelpers.MaxSelectedColumns} selected columns may be specified."
                    );
                RuleForEach(x => x.Request.SelectedColumns)
                    .NotEmpty()
                    .MaximumLength(128)
                    .When(x => x.Request.SelectedColumns is not null);
            }
        );
    }
}

/// <summary>
/// Validates <see cref="CancelDataTransferJobCommand"/>.
/// </summary>
public sealed class CancelDataTransferJobCommandValidator
    : AbstractValidator<CancelDataTransferJobCommand>
{
    public CancelDataTransferJobCommandValidator()
    {
        RuleFor(x => x.JobId).NotEmpty();
    }
}
