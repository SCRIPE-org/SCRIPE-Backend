using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for PublishOptionSetVersionCommand.
/// </summary>
public sealed class PublishOptionSetVersionCommandValidator : AbstractValidator<PublishOptionSetVersionCommand>
{
    public PublishOptionSetVersionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
