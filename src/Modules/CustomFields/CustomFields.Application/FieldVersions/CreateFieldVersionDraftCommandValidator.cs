using FluentValidation;

namespace CustomFields.Application.FieldVersions;

/// <summary>
/// Validator for CreateFieldVersionDraftCommandValidator.
/// </summary>
public sealed class CreateFieldVersionDraftCommandValidator : AbstractValidator<CreateFieldVersionDraftCommand>
{
    public CreateFieldVersionDraftCommandValidator()
    {
            RuleFor(v => v.FieldId).NotEmpty().MaximumLength(200);
        }
}
