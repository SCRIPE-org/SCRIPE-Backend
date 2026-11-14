using DataTransfer.Application.Commands;
using DataTransfer.Application.Queries;
using FluentValidation;

namespace DataTransfer.Application.Validators;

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
        RuleFor(x => x.Format).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Locale).NotEmpty().MaximumLength(16);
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
                RuleFor(x => x.Request.Format).NotEmpty().MaximumLength(16);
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
                RuleFor(x => x.Request.Format).NotEmpty().MaximumLength(16);
                RuleFor(x => x.Request.OriginalFileName).NotEmpty().MaximumLength(260);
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
                RuleFor(x => x.Request.Format).NotEmpty().MaximumLength(16);
                RuleFor(x => x.Request.Locale).NotEmpty().MaximumLength(16);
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
        RuleFor(x => x.EntityKey)
            .MaximumLength(128)
            .When(x => !string.IsNullOrEmpty(x.EntityKey));
        RuleFor(x => x.Search)
            .MaximumLength(128)
            .When(x => !string.IsNullOrEmpty(x.Search));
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
                RuleFor(x => x.Request.Mappings).NotNull();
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
public sealed class ListDataTransferJobsQueryValidator : AbstractValidator<ListDataTransferJobsQuery>
{
    public ListDataTransferJobsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.EntityKey)
            .MaximumLength(128)
            .When(x => !string.IsNullOrEmpty(x.EntityKey));
        RuleFor(x => x.Search)
            .MaximumLength(128)
            .When(x => !string.IsNullOrEmpty(x.Search));
        RuleFor(x => x.Status)
            .IsInEnum()
            .When(x => x.Status.HasValue);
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
        RuleFor(x => x.ArtifactKind).NotEmpty().MaximumLength(32);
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
                RuleFor(x => x.Request.Format).NotEmpty().MaximumLength(16);
                RuleFor(x => x.Request.Locale).NotEmpty().MaximumLength(16);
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
