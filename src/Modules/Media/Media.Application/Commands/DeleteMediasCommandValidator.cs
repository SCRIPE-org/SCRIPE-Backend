using FluentValidation;

namespace Media.Application.Commands;

/// <summary>
/// Validator for DeleteMediasCommand.
/// </summary>
public sealed class DeleteMediasCommandValidator : AbstractValidator<DeleteMediasCommand>
{
    public DeleteMediasCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
