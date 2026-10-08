using FluentValidation;

namespace Media.Application.Commands;

/// <summary>
/// Validator for UpdateMediasCommand.
/// </summary>
public sealed class UpdateMediasCommandValidator : AbstractValidator<UpdateMediasCommand>
{
    public UpdateMediasCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
    }
}
