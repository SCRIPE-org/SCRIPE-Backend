using FluentValidation;

namespace Media.Application.Queries;

/// <summary>
/// Validator for CreateDownloadSessionCommandValidator.
/// </summary>
public sealed class CreateDownloadSessionCommandValidator : AbstractValidator<CreateDownloadSessionCommand>
{
    public CreateDownloadSessionCommandValidator()
    {
        RuleFor(v => v.FilePath).NotEmpty().MaximumLength(200);
    }
}
