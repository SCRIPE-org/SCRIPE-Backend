using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for CreateFieldGroupCommand.
/// </summary>
public sealed class CreateFieldGroupCommandValidator : AbstractValidator<CreateFieldGroupCommand>
{
    public CreateFieldGroupCommandValidator()
    {
            RuleFor(v => v.EntityTypeKey).NotEmpty().MaximumLength(200);
    }
}
