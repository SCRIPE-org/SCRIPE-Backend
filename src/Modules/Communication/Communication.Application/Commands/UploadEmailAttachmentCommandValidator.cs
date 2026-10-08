using FluentValidation;

namespace Communication.Application.Commands;

/// <summary>
/// Validator for UploadEmailAttachmentCommand.
/// </summary>
public sealed class UploadEmailAttachmentCommandValidator : AbstractValidator<UploadEmailAttachmentCommand>
{
    public UploadEmailAttachmentCommandValidator()
    {
            RuleFor(v => v.FileName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ContentType).NotEmpty().MaximumLength(200);
    }
}
