using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteBlackoutCommand.
/// </summary>
public sealed class DeleteBlackoutCommandValidator : AbstractValidator<DeleteBlackoutCommand>
{
    public DeleteBlackoutCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.RowVersion).NotNull();
    }
}
