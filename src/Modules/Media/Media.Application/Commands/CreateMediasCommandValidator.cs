using FluentValidation;

namespace Media.Application.Commands;

/// <summary>
/// Validator for CreateMediasCommand.
/// </summary>
public sealed class CreateMediasCommandValidator : AbstractValidator<CreateMediasCommand>
{
    public CreateMediasCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
    }
}
