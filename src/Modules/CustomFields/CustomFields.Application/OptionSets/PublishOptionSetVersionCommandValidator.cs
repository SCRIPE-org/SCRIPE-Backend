using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for PublishOptionSetVersionCommandValidator.
/// </summary>
public sealed class PublishOptionSetVersionCommandValidator : AbstractValidator<PublishOptionSetVersionCommand>
{
    public PublishOptionSetVersionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
