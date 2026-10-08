using FluentValidation;

namespace Communication.Application.Commands;

/// <summary>
/// Validator for UploadEmailImageCommand.
/// </summary>
public sealed class UploadEmailImageCommandValidator : AbstractValidator<UploadEmailImageCommand>
{
    public UploadEmailImageCommandValidator()
    {
            RuleFor(v => v.FileName).NotEmpty().MaximumLength(200);
    }
}
