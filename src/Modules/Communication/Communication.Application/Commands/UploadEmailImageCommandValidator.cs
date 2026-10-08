using FluentValidation;

namespace Communication.Application.Commands;

/// <summary>
/// Validator for UploadEmailImageCommandValidator.
/// </summary>
public sealed class UploadEmailImageCommandValidator : AbstractValidator<UploadEmailImageCommand>
{
    public UploadEmailImageCommandValidator()
    {
            RuleFor(v => v.FileName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ContentStream).NotNull();
        }
}
