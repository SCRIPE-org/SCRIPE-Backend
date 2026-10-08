using FluentValidation;

namespace Media.Application.Commands;

/// <summary>
/// Validator for StartUploadSessionCommandValidator.
/// </summary>
public sealed class StartUploadSessionCommandValidator : AbstractValidator<StartUploadSessionCommand>
{
    public StartUploadSessionCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ContentType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Size).NotEmpty();
            RuleFor(v => v.TotalChunks).NotEmpty();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
        }
}
