using FluentValidation;

namespace Media.Application.Commands;

/// <summary>
/// Validator for StartUploadSessionCommand.
/// </summary>
public sealed class StartUploadSessionCommandValidator
    : AbstractValidator<StartUploadSessionCommand>
{
    public StartUploadSessionCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.ContentType).NotEmpty().MaximumLength(200);
        RuleFor(v => v.OwnerEntityTypeKey)
            .MaximumLength(200)
            .When(v => v.OwnerEntityTypeKey != null);
    }
}
