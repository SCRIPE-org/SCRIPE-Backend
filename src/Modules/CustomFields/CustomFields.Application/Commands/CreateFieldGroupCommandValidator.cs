using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for CreateFieldGroupCommandValidator.
/// </summary>
public sealed class CreateFieldGroupCommandValidator : AbstractValidator<CreateFieldGroupCommand>
{
    public CreateFieldGroupCommandValidator()
    {
            RuleFor(v => v.EntityTypeKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.second).NotNull();
            RuleFor(v => v.DTO).NotNull();
            RuleFor(v => v.(IsGlobal).NotNull();
        }
}
