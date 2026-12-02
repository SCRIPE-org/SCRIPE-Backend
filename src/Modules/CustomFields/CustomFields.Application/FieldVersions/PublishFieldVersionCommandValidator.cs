using FluentValidation;

namespace CustomFields.Application.FieldVersions;

/// <summary>
/// Validator for PublishFieldVersionCommand.
/// </summary>
public sealed class PublishFieldVersionCommandValidator
    : AbstractValidator<PublishFieldVersionCommand>
{
    public PublishFieldVersionCommandValidator()
    {
        RuleFor(v => v.FieldId).NotEmpty();
    }
}
