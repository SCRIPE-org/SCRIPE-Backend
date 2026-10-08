using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteBlackoutCommandValidator.
/// </summary>
public sealed class DeleteBlackoutCommandValidator : AbstractValidator<DeleteBlackoutCommand>
{
    public DeleteBlackoutCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ExpectedVersion).NotEmpty();
            RuleFor(v => v.default!).NotNull();
        }
}
