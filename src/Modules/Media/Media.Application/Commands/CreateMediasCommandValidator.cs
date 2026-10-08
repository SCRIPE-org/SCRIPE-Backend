using FluentValidation;

namespace Media.Application.Commands;

/// <summary>
/// Validator for CreateMediasCommandValidator.
/// </summary>
public sealed class CreateMediasCommandValidator : AbstractValidator<CreateMediasCommand>
{
    public CreateMediasCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
        }
}
