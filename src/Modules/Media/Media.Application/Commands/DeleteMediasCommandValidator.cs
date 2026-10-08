using FluentValidation;

namespace Media.Application.Commands;

/// <summary>
/// Validator for DeleteMediasCommandValidator.
/// </summary>
public sealed class DeleteMediasCommandValidator : AbstractValidator<DeleteMediasCommand>
{
    public DeleteMediasCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
